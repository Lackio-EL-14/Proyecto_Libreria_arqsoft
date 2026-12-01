using Libreria.Servicio.Productos.Application.Abstractions;
using Libreria.Servicio.Productos.Application.Mensajeria;
using Libreria.Servicio.Productos.Application.Mensajeria.Eventos;
using Libreria.Servicio.Productos.Domain;
using Libreria.Servicio.Productos.Infrastructure.Mensajeria;
using Libreria.Servicio.Productos.Infrastructure.Transacciones;
using Libreria.Servicio.Productos.Tests.Integracion;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using MongoDB.Bson;
using MongoDB.Driver;
using RabbitMQ.Client;

namespace Libreria.Servicio.Productos.Tests.Mensajeria;

/// <summary>
/// US-146 contra MongoDB (<c>rs0</c>) y RabbitMQ reales, la prueba del planning: «publicar dos veces el mismo
/// <c>venta.registrada</c> → el stock se descuenta una sola vez y se publica un solo <c>stock.descontado</c>».
/// La estrategia de prueba hace lo que hará la de US-154 (descontar y avisar), en una base desechable.
/// </summary>
public sealed class IdempotenciaMongoTests : IAsyncLifetime
{
    private static readonly TimeSpan Espera = TimeSpan.FromSeconds(20);

    private readonly string _nombreBase = $"pruebas_idempotencia_{Guid.NewGuid():N}";
    private readonly ContadorDescuentos _contador = new();
    private MongoClient _cliente = null!;
    private IMongoDatabase _base = null!;

    public async Task InitializeAsync()
    {
        var cadena = Environment.GetEnvironmentVariable(MongoFactAttribute.Variable);
        if (string.IsNullOrEmpty(cadena))
        {
            return;
        }

        _cliente = new MongoClient(cadena);
        _base = _cliente.GetDatabase(_nombreBase);

        // Como en producción: las colecciones e índices existen antes de las transacciones.
        await _base.GetCollection<BsonDocument>("stock_prueba").InsertOneAsync(new BsonDocument { ["_id"] = "producto", ["stock"] = 10 });
        await new AlmacenOutboxMongo(_base).ObtenerPendientesAsync(1, CancellationToken.None);
        await _base.CreateCollectionAsync(DocumentoMensajeProcesado.Coleccion);
    }

    public async Task DisposeAsync()
    {
        if (_cliente is not null)
        {
            await _cliente.DropDatabaseAsync(_nombreBase);
        }
    }

    [MongoFact]
    public async Task El_mismo_venta_registrada_procesado_dos_veces_descuenta_y_avisa_una_sola_vez()
    {
        var servicios = new ServiceCollection();
        RegistrarMongoYEstrategia(servicios, RoutingKeysSaga.VentaRegistrada);
        var proveedor = servicios.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
        using (var scope = proveedor.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<IMensajesProcesados>().PrepararAsync();
        }

        var procesador = new ProcesadorMensajes(proveedor.GetRequiredService<IServiceScopeFactory>(), NullLogger<ProcesadorMensajes>.Instance);
        var json = MensajesDePrueba.Json();

        var primera = await procesador.ProcesarAsync(RoutingKeysSaga.VentaRegistrada, MensajesDePrueba.Bytes(json), 0, CancellationToken.None);
        var segunda = await procesador.ProcesarAsync(RoutingKeysSaga.VentaRegistrada, MensajesDePrueba.Bytes(json), 0, CancellationToken.None);

        Assert.Equal(DecisionMensaje.Confirmar, primera);
        Assert.Equal(DecisionMensaje.Confirmar, segunda);
        await VerificarUnaSolaVezAsync();
    }

    [MongoFact]
    public async Task Publicado_dos_veces_por_RabbitMQ_descuenta_y_avisa_una_sola_vez()
    {
        if (new RabbitFactAttribute().Skip is not null)
        {
            return;
        }

        var cola = $"pruebas.idempotencia.{Guid.NewGuid():N}";
        var routingKey = $"prueba.idempotencia.{Guid.NewGuid():N}";
        var builder = Host.CreateApplicationBuilder();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["RabbitMQ:Host"] = "localhost",
            ["RabbitMQ:Cola"] = cola,
            ["RabbitMQ:PublicadorOutboxHabilitado"] = "false"
        });
        builder.Configuration.AddEnvironmentVariables();
        builder.Services.AddMensajeriaSaga(builder.Configuration, colaPorDefecto: cola);
        RegistrarMongoYEstrategia(builder.Services, routingKey);

        using var host = builder.Build();
        await host.StartAsync();
        var conexion = host.Services.GetRequiredService<ConexionRabbitMq>();

        try
        {
            await EsperarAsync(() => ContarConsumidores(conexion, cola) > 0);
            var publicador = host.Services.GetRequiredService<IEventPublisher>();
            var messageId = Guid.NewGuid();
            var mensaje = new MensajeSalida(messageId, routingKey, MensajesDePrueba.Json(messageId.ToString()));

            // El mismo mensaje dos veces (lo que pasa si el outbox se reenvía o RabbitMQ lo vuelve a entregar).
            await publicador.PublicarAsync(mensaje);
            await publicador.PublicarAsync(mensaje);

            await EsperarAsync(() => ContarMensajesProcesados() == 1 && ContarMensajesEnCola(conexion, cola) == 0);
            await Task.Delay(500);
            await VerificarUnaSolaVezAsync();
        }
        finally
        {
            using (var canal = conexion.Obtener().CreateModel())
            {
                canal.QueueDelete(cola);
            }

            await host.StopAsync();
        }
    }

    private async Task VerificarUnaSolaVezAsync()
    {
        Assert.Equal(1, _contador.Ejecuciones);
        var stock = (await _base.GetCollection<BsonDocument>("stock_prueba").Find(new BsonDocument("_id", "producto")).FirstAsync())["stock"].AsInt32;
        Assert.Equal(7, stock);
        Assert.Equal(1, await _base.GetCollection<DocumentoOutbox>(DocumentoOutbox.Coleccion).CountDocumentsAsync(d => d.RoutingKey == RoutingKeysSaga.StockDescontado));
        Assert.Equal(1, ContarMensajesProcesados());
    }

    private void RegistrarMongoYEstrategia(IServiceCollection servicios, string routingKey)
    {
        servicios.AddSingleton<IMongoClient>(_cliente);
        servicios.AddSingleton(_base);
        servicios.AddUnidadDeTrabajoMongo();
        servicios.AddScoped<IOutbox, OutboxMongo>();
        servicios.AddScoped<IMensajesProcesados, MensajesProcesadosMongo>();
        servicios.AddScoped<ContextoMensaje>();
        servicios.AddScoped<UsuarioActualDesdeMensaje>();
        servicios.AddScoped<DespachadorEventos>();
        servicios.AddSingleton(_contador);
        servicios.AddScoped<IManejadorEvento>(sp => new ManejadorDescontarDePrueba(
            routingKey,
            sp.GetRequiredService<IUnidadDeTrabajo>(),
            sp.GetRequiredService<SesionMongo>(),
            sp.GetRequiredService<IOutbox>(),
            sp.GetRequiredService<IMongoDatabase>(),
            sp.GetRequiredService<ContadorDescuentos>()));
    }

    private long ContarMensajesProcesados() =>
        _base.GetCollection<DocumentoMensajeProcesado>(DocumentoMensajeProcesado.Coleccion).CountDocuments(FilterDefinition<DocumentoMensajeProcesado>.Empty);

    private static uint ContarConsumidores(ConexionRabbitMq conexion, string cola)
    {
        try
        {
            using var canal = conexion.Obtener().CreateModel();
            return canal.QueueDeclarePassive(cola).ConsumerCount;
        }
        catch (RabbitMQ.Client.Exceptions.OperationInterruptedException)
        {
            return 0;
        }
    }

    private static uint ContarMensajesEnCola(ConexionRabbitMq conexion, string cola)
    {
        using var canal = conexion.Obtener().CreateModel();
        return canal.QueueDeclarePassive(cola).MessageCount;
    }

    private static async Task EsperarAsync(Func<bool> condicion)
    {
        var limite = DateTime.UtcNow + Espera;
        while (!condicion())
        {
            if (DateTime.UtcNow > limite)
            {
                throw new TimeoutException("La condición no se cumplió a tiempo.");
            }

            await Task.Delay(100);
        }
    }

    /// <summary>Lo que hará la estrategia de venta.registrada (US-154): descontar stock y avisar stock.descontado.</summary>
    private sealed class ManejadorDescontarDePrueba(
        string routingKey, IUnidadDeTrabajo unidadDeTrabajo, SesionMongo sesion, IOutbox outbox, IMongoDatabase baseDeDatos, ContadorDescuentos contador)
        : IManejadorEvento
    {
        public string RoutingKey { get; } = routingKey;

        public Task<Result> ManejarAsync(MensajeSaga mensaje, CancellationToken cancellationToken) =>
            unidadDeTrabajo.EjecutarAsync(async ct =>
            {
                contador.Incrementar();
                await baseDeDatos.GetCollection<BsonDocument>("stock_prueba").UpdateOneAsync(
                    sesion.Sesion,
                    new BsonDocument("_id", "producto"),
                    new BsonDocument("$inc", new BsonDocument("stock", -3)),
                    cancellationToken: ct);
                await outbox.GuardarAsync(MensajeSalida.Crear(
                    RoutingKeysSaga.StockDescontado,
                    new StockDescontado(Guid.NewGuid(), mensaje.VentaId, mensaje.UsuarioId, mensaje.NombreUsuario, DateTime.UtcNow)), ct);
                return Result.Success();
            }, cancellationToken);
    }

    private sealed class ContadorDescuentos
    {
        private int _ejecuciones;

        public int Ejecuciones => Volatile.Read(ref _ejecuciones);

        public void Incrementar() => Interlocked.Increment(ref _ejecuciones);
    }
}
