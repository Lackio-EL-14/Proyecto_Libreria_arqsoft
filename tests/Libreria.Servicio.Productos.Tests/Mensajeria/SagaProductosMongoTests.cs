using System.Text;
using Libreria.Servicio.Productos.Application.Abstractions;
using Libreria.Servicio.Productos.Application.Mensajeria;
using Libreria.Servicio.Productos.Application.Mensajeria.Eventos;
using Libreria.Servicio.Productos.Application.Mensajeria.Manejadores;
using Libreria.Servicio.Productos.Application.UseCases.Stock;
using Libreria.Servicio.Productos.Domain;
using Libreria.Servicio.Productos.Domain.Entities;
using Libreria.Servicio.Productos.Infrastructure.Mensajeria;
using Libreria.Servicio.Productos.Infrastructure.Mongo;
using Libreria.Servicio.Productos.Infrastructure.Repositories;
using Libreria.Servicio.Productos.Infrastructure.Seguridad;
using Libreria.Servicio.Productos.Infrastructure.Transacciones;
using Libreria.Servicio.Productos.Tests.Integracion;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using MongoDB.Driver;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;

namespace Libreria.Servicio.Productos.Tests.Mensajeria;

public sealed class SagaProductosMongoTests : IAsyncLifetime
{
    private const string Cuaderno = "6750d0000000000000000001";
    private const string Libro = "6750d0000000000000000003";
    private const string Inexistente = "ffffffffffffffffffffffff";

    private readonly string _nombreBase =
        $"pruebas_saga_us154_{Guid.NewGuid():N}";

    private MongoClient _cliente = null!;
    private IMongoDatabase _base = null!;
    private MongoContext _context = null!;
    private ServiceProvider _proveedor = null!;
    private ProcesadorMensajes _procesador = null!;

    private readonly ControlFallaOutbox _control = new();

    public async Task InitializeAsync()
    {
        var cadena = Environment.GetEnvironmentVariable(
            MongoFactAttribute.Variable);

        if (string.IsNullOrWhiteSpace(cadena))
            return;

        MongoSerialization.Configurar();

        _cliente = new MongoClient(cadena);
        _base = _cliente.GetDatabase(_nombreBase);

        await _base.CreateCollectionAsync("productos");
        await _base.CreateCollectionAsync("movimientosStock");
        await _base.CreateCollectionAsync(
            DocumentoMensajeProcesado.Coleccion);

        _context = new MongoContext(_base);

        await _context.Productos.InsertManyAsync(
        [
            CrearProducto(Cuaderno, "Cuaderno Espiral", 150),
            CrearProducto(Libro, "Libro Matemáticas", 40)
        ]);

        // Preparar la colección e índices del Outbox.
        await new AlmacenOutboxMongo(_base)
            .ObtenerPendientesAsync(1, CancellationToken.None);

        var servicios = new ServiceCollection();

        servicios.AddSingleton<IMongoClient>(_cliente);
        servicios.AddSingleton<IMongoDatabase>(_base);
        servicios.AddSingleton(_context);
        servicios.AddSingleton(_control);

        servicios.AddUnidadDeTrabajoMongo();

        servicios.AddHttpContextAccessor();
        servicios.AddScoped<ContextoMensaje>();
        servicios.AddScoped<UsuarioActualDesdeToken>();
        servicios.AddScoped<UsuarioActualDesdeMensaje>();
        servicios.AddScoped<
            IUsuarioActual,
            UsuarioActualContextual>();

        servicios.AddScoped<
            IStockRepository,
            MongoStockRepository>();

        servicios.AddScoped<
            IMovimientoStockRepository,
            MongoMovimientoStockRepository>();

        servicios.AddScoped<OutboxMongo>();

        servicios.AddScoped<IOutbox>(sp =>
            new OutboxConFalla(
                sp.GetRequiredService<OutboxMongo>(),
                sp.GetRequiredService<ControlFallaOutbox>()));

        servicios.AddScoped<
            IMensajesProcesados,
            MensajesProcesadosMongo>();

        servicios.AddScoped<DescontarStockVentaUseCase>();
        servicios.AddScoped<RestaurarStockVentaUseCase>();

        servicios.AddScoped<ProcesarVentaRegistradaUseCase>();
        servicios.AddScoped<ProcesarVentaAnulacionUseCase>();

        servicios.AddScoped<
            IManejadorEvento,
            VentaRegistradaManejador>();

        servicios.AddScoped<
            IManejadorEvento,
            VentaAnulacionSolicitadaManejador>();

        servicios.AddScoped<DespachadorEventos>();

        _proveedor = servicios.BuildServiceProvider(
            new ServiceProviderOptions
            {
                ValidateScopes = true,
                ValidateOnBuild = true
            });

        await using (var scope = _proveedor.CreateAsyncScope())
        {
            await scope.ServiceProvider
                .GetRequiredService<IMensajesProcesados>()
                .PrepararAsync();
        }

        _procesador = new ProcesadorMensajes(
            _proveedor.GetRequiredService<IServiceScopeFactory>(),
            NullLogger<ProcesadorMensajes>.Instance);
    }

    public async Task DisposeAsync()
    {
        if (_proveedor is not null)
            await _proveedor.DisposeAsync();

        if (_cliente is not null)
            await _cliente.DropDatabaseAsync(_nombreBase);
    }

    private static Producto CrearProducto(
        string id,
        string nombre,
        int stock) => new()
    {
        Id = id,
        Nombre = nombre,
        Stock = stock,
        Estado = true,
        PrecioVenta = 15m,
        CostoAdquisicionActual = 10m,
        UsuarioCreacionId = 1,
        FechaCreacion = DateTime.UtcNow
    };

    private static MensajeSalida Venta(
        params LineaEvento[] lineas) =>
        MensajeSalida.Crear(
            RoutingKeysSaga.VentaRegistrada,
            new VentaRegistrada(
                Guid.NewGuid(), 4, 2, "vendedor",
                DateTime.UtcNow, lineas));

    private static MensajeSalida Anulacion(
        params LineaEvento[] lineas) =>
        MensajeSalida.Crear(
            RoutingKeysSaga.VentaAnulacionSolicitada,
            new VentaAnulacionSolicitada(
                Guid.NewGuid(), 4, 1, "admin",
                DateTime.UtcNow, lineas));

    private Task<DecisionMensaje> ProcesarAsync(
        MensajeSalida mensaje,
        int intentosPrevios = 0) =>
        _procesador.ProcesarAsync(
            mensaje.RoutingKey,
            Encoding.UTF8.GetBytes(mensaje.ContenidoJson),
            intentosPrevios,
            CancellationToken.None);

    private Task<Producto> ProductoAsync(string id) =>
        _context.Productos.Find(p => p.Id == id).FirstAsync();

    private Task<long> ContarProcesadosAsync() =>
        _base.GetCollection<DocumentoMensajeProcesado>(
            DocumentoMensajeProcesado.Coleccion)
            .CountDocumentsAsync(
                FilterDefinition<DocumentoMensajeProcesado>.Empty);

    private Task<List<MovimientoStock>> MovimientosAsync() =>
        _context.MovimientosStock
            .Find(FilterDefinition<MovimientoStock>.Empty)
            .ToListAsync();

    private Task<List<DocumentoOutbox>> EventosAsync() =>
        _base.GetCollection<DocumentoOutbox>(
            DocumentoOutbox.Coleccion)
            .Find(FilterDefinition<DocumentoOutbox>.Empty)
            .ToListAsync();

    [MongoFact]
    public async Task Venta_duplicada_descuenta_y_responde_una_sola_vez()
    {
        var venta = Venta(
            new(Cuaderno, 10),
            new(Libro, 2));

        Assert.Equal(
            DecisionMensaje.Confirmar,
            await ProcesarAsync(venta));

        Assert.Equal(
            DecisionMensaje.Confirmar,
            await ProcesarAsync(venta));

        var cuaderno = await ProductoAsync(Cuaderno);
        var libro = await ProductoAsync(Libro);

        Assert.Equal(140, cuaderno.Stock);
        Assert.Equal(38, libro.Stock);

        Assert.Equal(2, cuaderno.UsuarioModificacionId);
        Assert.Equal(2, libro.UsuarioModificacionId);

        var movimientos = await MovimientosAsync();

        Assert.Equal(2, movimientos.Count);

        Assert.All(movimientos, movimiento =>
        {
            Assert.Equal(venta.MessageId, movimiento.MessageId);
            Assert.Equal(2, movimiento.UsuarioId);
            Assert.Equal(4, movimiento.VentaId);
            Assert.Equal(TipoMovimientoStock.Venta, movimiento.Tipo);
        });

        var evento = Assert.Single(await EventosAsync());

        Assert.Equal(
            RoutingKeysSaga.StockDescontado,
            evento.RoutingKey);

        Assert.NotEqual(
            venta.MessageId.ToString("D"),
            evento.MessageId);

        Assert.Equal(1L, await ContarProcesadosAsync());
    }

    [MongoFact]
    public async Task Rechazo_duplicado_no_descuenta_aunque_despues_haya_stock()
    {
        var venta = Venta(
            new(Cuaderno, 10),
            new(Libro, 100));

        Assert.Equal(
            DecisionMensaje.Confirmar,
            await ProcesarAsync(venta));

        Assert.Equal(150, (await ProductoAsync(Cuaderno)).Stock);
        Assert.Equal(40, (await ProductoAsync(Libro)).Stock);
        Assert.Empty(await MovimientosAsync());

        // El stock aumenta después del rechazo.
        await _context.Productos.UpdateOneAsync(
            p => p.Id == Libro,
            Builders<Producto>.Update.Set(p => p.Stock, 200));

        // Reenviar el mensaje original no debe convertir
        // una venta ya rechazada en una venta aceptada.
        Assert.Equal(
            DecisionMensaje.Confirmar,
            await ProcesarAsync(venta));

        Assert.Equal(150, (await ProductoAsync(Cuaderno)).Stock);
        Assert.Equal(200, (await ProductoAsync(Libro)).Stock);
        Assert.Empty(await MovimientosAsync());

        var evento = Assert.Single(await EventosAsync());

        Assert.Equal(
            RoutingKeysSaga.StockRechazado,
            evento.RoutingKey);

        Assert.Equal(1L, await ContarProcesadosAsync());
    }

    [MongoFact]
    public async Task Venta_y_anulacion_duplicada_recuperan_el_stock_original()
    {
        var venta = Venta(
            new(Cuaderno, 10),
            new(Libro, 2));

        Assert.Equal(
            DecisionMensaje.Confirmar,
            await ProcesarAsync(venta));

        Assert.Equal(140, (await ProductoAsync(Cuaderno)).Stock);
        Assert.Equal(38, (await ProductoAsync(Libro)).Stock);

        var anulacion = Anulacion(
            new(Cuaderno, 10),
            new(Libro, 2));

        Assert.Equal(
            DecisionMensaje.Confirmar,
            await ProcesarAsync(anulacion));

        Assert.Equal(
            DecisionMensaje.Confirmar,
            await ProcesarAsync(anulacion));

        var cuaderno = await ProductoAsync(Cuaderno);
        var libro = await ProductoAsync(Libro);

        Assert.Equal(150, cuaderno.Stock);
        Assert.Equal(40, libro.Stock);

        Assert.Equal(1, cuaderno.UsuarioModificacionId);
        Assert.Equal(1, libro.UsuarioModificacionId);

        var movimientos = await MovimientosAsync();

        Assert.Equal(4, movimientos.Count);

        Assert.Equal(2, movimientos.Count(m =>
            m.MessageId == venta.MessageId &&
            m.UsuarioId == 2 &&
            m.Tipo == TipoMovimientoStock.Venta));

        Assert.Equal(2, movimientos.Count(m =>
            m.MessageId == anulacion.MessageId &&
            m.UsuarioId == 1 &&
            m.Tipo == TipoMovimientoStock.Anulacion));

        var eventos = await EventosAsync();

        Assert.Equal(2, eventos.Count);

        Assert.Single(eventos,
            e => e.RoutingKey == RoutingKeysSaga.StockDescontado);

        Assert.Single(eventos,
            e => e.RoutingKey == RoutingKeysSaga.StockRestaurado);

        Assert.Equal(2L, await ContarProcesadosAsync());
    }

    [MongoFact]
    public async Task Restauracion_fallida_registra_respuesta_una_sola_vez()
    {
        var anulacion = Anulacion(
            new(Cuaderno, 10),
            new(Inexistente, 2));

        Assert.Equal(
            DecisionMensaje.Confirmar,
            await ProcesarAsync(anulacion));

        Assert.Equal(
            DecisionMensaje.Confirmar,
            await ProcesarAsync(anulacion));

        Assert.Equal(150, (await ProductoAsync(Cuaderno)).Stock);
        Assert.Equal(40, (await ProductoAsync(Libro)).Stock);

        Assert.Empty(await MovimientosAsync());

        var evento = Assert.Single(await EventosAsync());

        Assert.Equal(
            RoutingKeysSaga.StockRestauracionFallida,
            evento.RoutingKey);

        Assert.Equal(1L, await ContarProcesadosAsync());
    }

    [MongoFact]
    public async Task Falla_despues_de_insertar_outbox_revierte_todo_y_permite_reintentar()
    {
        var venta = Venta(
            new(Cuaderno, 10),
            new(Libro, 2));

        _control.Fallar = true;

        Assert.Equal(
            DecisionMensaje.Reintentar,
            await ProcesarAsync(venta));

        // La falla ocurre después de escribir en las cuatro
        // colecciones, pero antes de confirmar la transacción.
        Assert.Equal(150, (await ProductoAsync(Cuaderno)).Stock);
        Assert.Equal(40, (await ProductoAsync(Libro)).Stock);

        Assert.Null(
            (await ProductoAsync(Cuaderno)).UsuarioModificacionId);

        Assert.Empty(await MovimientosAsync());
        Assert.Empty(await EventosAsync());
        Assert.Equal(0L, await ContarProcesadosAsync());

        _control.Fallar = false;

        Assert.Equal(
            DecisionMensaje.Confirmar,
            await ProcesarAsync(venta, intentosPrevios: 1));

        Assert.Equal(140, (await ProductoAsync(Cuaderno)).Stock);
        Assert.Equal(38, (await ProductoAsync(Libro)).Stock);

        Assert.Equal(2, (await MovimientosAsync()).Count);

        var evento = Assert.Single(await EventosAsync());

        Assert.Equal(
            RoutingKeysSaga.StockDescontado,
            evento.RoutingKey);

        Assert.Equal(1L, await ContarProcesadosAsync());
    }

    [MongoFact]
    public async Task Falla_del_outbox_de_anulacion_no_restaura_hasta_el_reintento()
    {
        var venta = Venta(
            new(Cuaderno, 10),
            new(Libro, 2));

        Assert.Equal(
            DecisionMensaje.Confirmar,
            await ProcesarAsync(venta));

        var anulacion = Anulacion(
            new(Cuaderno, 10),
            new(Libro, 2));

        _control.Fallar = true;

        Assert.Equal(
            DecisionMensaje.Reintentar,
            await ProcesarAsync(anulacion));

        Assert.Equal(140, (await ProductoAsync(Cuaderno)).Stock);
        Assert.Equal(38, (await ProductoAsync(Libro)).Stock);

        Assert.Equal(2,
            (await ProductoAsync(Cuaderno)).UsuarioModificacionId);

        Assert.Equal(2, (await MovimientosAsync()).Count);
        Assert.Single(await EventosAsync());
        Assert.Equal(1L, await ContarProcesadosAsync());

        _control.Fallar = false;

        Assert.Equal(
            DecisionMensaje.Confirmar,
            await ProcesarAsync(anulacion, intentosPrevios: 1));

        Assert.Equal(150, (await ProductoAsync(Cuaderno)).Stock);
        Assert.Equal(40, (await ProductoAsync(Libro)).Stock);

        Assert.Equal(1,
            (await ProductoAsync(Cuaderno)).UsuarioModificacionId);

        Assert.Equal(4, (await MovimientosAsync()).Count);
        Assert.Equal(2, (await EventosAsync()).Count);
        Assert.Equal(2L, await ContarProcesadosAsync());
    }

    [MongoFact]
    public async Task Lineas_invalidas_no_dejan_cambios_y_terminan_en_decision_dlq()
    {
        var venta = Venta(new LineaEvento("id-invalido", 10));

        Assert.Equal(
            DecisionMensaje.Reintentar,
            await ProcesarAsync(venta, intentosPrevios: 0));

        Assert.Equal(
            DecisionMensaje.Reintentar,
            await ProcesarAsync(venta, intentosPrevios: 1));

        Assert.Equal(
            DecisionMensaje.MensajeMuerto,
            await ProcesarAsync(venta, intentosPrevios: 2));

        Assert.Equal(150, (await ProductoAsync(Cuaderno)).Stock);
        Assert.Equal(40, (await ProductoAsync(Libro)).Stock);

        Assert.Empty(await MovimientosAsync());
        Assert.Empty(await EventosAsync());
        Assert.Equal(0L, await ContarProcesadosAsync());
    }


    [SagaRabbitFact]
    public async Task RabbitMQ_procesa_venta_anulacion_rechazos_y_dlq()
    {
        using var limite = new CancellationTokenSource(
            TimeSpan.FromSeconds(45));

        var ct = limite.Token;

        var vhost = Environment.GetEnvironmentVariable(
            "US154_RABBIT_VHOST")!;

        Assert.StartsWith("us154-pruebas-", vhost);

        var exchange = $"pruebas.saga.{Guid.NewGuid():N}";
        var colaProductos = $"{exchange}.productos";
        var colaRespuestas = $"{exchange}.respuestas";

        var serviciosRabbit = new ServiceCollection();

        serviciosRabbit.AddLogging();

        serviciosRabbit.Configure<OpcionesRabbitMq>(opciones =>
        {
            opciones.Host = Environment.GetEnvironmentVariable(
                "RabbitMQ__Host") ?? "localhost";

            opciones.User = Environment.GetEnvironmentVariable(
                "RabbitMQ__User");

            opciones.Password = Environment.GetEnvironmentVariable(
                "RabbitMQ__Password");

            opciones.VirtualHost = vhost;
            opciones.Exchange = exchange;
            opciones.Cola = colaProductos;
            opciones.Prefetch = 1;
            opciones.SegundosEntreReconexiones = 1;
        });

        serviciosRabbit.AddSingleton<ConexionRabbitMq>();

        serviciosRabbit.AddSingleton<
            IEventPublisher,
            RabbitMqEventPublisher>();

        using var proveedorRabbit =
            serviciosRabbit.BuildServiceProvider();

        var conexion = proveedorRabbit
            .GetRequiredService<ConexionRabbitMq>();

        var opcionesRabbit = proveedorRabbit
            .GetRequiredService<IOptions<OpcionesRabbitMq>>();

        var publicador = proveedorRabbit
            .GetRequiredService<IEventPublisher>();

        using var canal = conexion.Obtener().CreateModel();

        TopologiaSaga.DeclararExchanges(canal, exchange);

        TopologiaSaga.DeclararCola(
            canal,
            exchange,
            colaProductos,
            [
                RoutingKeysSaga.VentaRegistrada,
                RoutingKeysSaga.VentaAnulacionSolicitada
            ]);

        canal.QueueDeclare(
            colaRespuestas,
            durable: false,
            exclusive: false,
            autoDelete: false);

        canal.QueueBind(
            colaRespuestas,
            exchange,
            "stock.#");

        using var consumidor = new ConsumidorRabbitMq(
            conexion,
            _procesador,
            _proveedor.GetRequiredService<IServiceScopeFactory>(),
            opcionesRabbit,
            NullLogger<ConsumidorRabbitMq>.Instance);

        var almacen = new AlmacenOutboxMongo(_base);

        var procesadorOutbox = new ProcesadorOutbox(
            almacen,
            publicador,
            NullLogger<ProcesadorOutbox>.Instance);

        async Task<BasicGetResult> RecibirAsync(
            string cola,
            bool publicarOutbox = false)
        {
            while (true)
            {
                ct.ThrowIfCancellationRequested();

                if (publicarOutbox)
                    await procesadorOutbox.ProcesarLoteAsync(ct);

                var entrega = canal.BasicGet(
                    cola, autoAck: true);

                if (entrega is not null)
                    return entrega;

                await Task.Delay(100, ct);
            }
        }

        async Task VerificarRespuestaAsync(
            MensajeSalida entrada,
            string routingKey)
        {
            var entrega = await RecibirAsync(
                colaRespuestas, publicarOutbox: true);

            Assert.Equal(routingKey, entrega.RoutingKey);

            var respuesta = MensajeSaga.Crear(
                entrega.RoutingKey,
                Encoding.UTF8.GetString(entrega.Body.ToArray()));

            Assert.True(respuesta.IsSuccess);

            var original = MensajeSaga.Crear(
                entrada.RoutingKey,
                entrada.ContenidoJson).Valor;

            Assert.Equal(
                original.VentaId, respuesta.Valor.VentaId);

            Assert.Equal(
                original.UsuarioId, respuesta.Valor.UsuarioId);

            Assert.Equal(
                original.NombreUsuario,
                respuesta.Valor.NombreUsuario);

            Assert.NotEqual(
                original.MessageId, respuesta.Valor.MessageId);
        }

        try
        {
            await consumidor.StartAsync(ct);

            // No publicar hasta que el consumidor esté conectado.
            while (canal.QueueDeclarePassive(
                colaProductos).ConsumerCount == 0)
            {
                await Task.Delay(100, ct);
            }

            // 1. Venta aceptada, publicada dos veces.
            var venta = Venta(
                new(Cuaderno, 10),
                new(Libro, 2));

            await publicador.PublicarAsync(venta, ct);
            await publicador.PublicarAsync(venta, ct);

            await VerificarRespuestaAsync(
                venta, RoutingKeysSaga.StockDescontado);

            Assert.Equal(
                140, (await ProductoAsync(Cuaderno)).Stock);

            Assert.Equal(
                38, (await ProductoAsync(Libro)).Stock);

            Assert.Equal(
                2, (await ProductoAsync(Cuaderno))
                    .UsuarioModificacionId);

            // 2. Anulación aceptada, publicada dos veces.
            var anulacion = Anulacion(
                new(Cuaderno, 10),
                new(Libro, 2));

            await publicador.PublicarAsync(anulacion, ct);
            await publicador.PublicarAsync(anulacion, ct);

            await VerificarRespuestaAsync(
                anulacion, RoutingKeysSaga.StockRestaurado);

            Assert.Equal(
                150, (await ProductoAsync(Cuaderno)).Stock);

            Assert.Equal(
                40, (await ProductoAsync(Libro)).Stock);

            Assert.Equal(
                1, (await ProductoAsync(Cuaderno))
                    .UsuarioModificacionId);

            // 3. Rechazo por stock insuficiente.
            var rechazo = Venta(
                new(Cuaderno, 10),
                new(Libro, 1000));

            await publicador.PublicarAsync(rechazo, ct);

            await VerificarRespuestaAsync(
                rechazo, RoutingKeysSaga.StockRechazado);

            // 4. Restauración fallida.
            var restauracionFallida = Anulacion(
                new(Cuaderno, 10),
                new(Inexistente, 2));

            await publicador.PublicarAsync(
                restauracionFallida, ct);

            await VerificarRespuestaAsync(
                restauracionFallida,
                RoutingKeysSaga.StockRestauracionFallida);

            // 5. Mensaje inválido: debe llegar físicamente a DLQ.
            var invalido = Venta(
                new LineaEvento("id-invalido", 10));

            await publicador.PublicarAsync(invalido, ct);

            var muerto = await RecibirAsync(
                TopologiaSaga.ColaMensajesMuertos);

            var mensajeMuerto = MensajeSaga.Crear(
                invalido.RoutingKey,
                Encoding.UTF8.GetString(muerto.Body.ToArray()));

            Assert.True(mensajeMuerto.IsSuccess);

            Assert.Equal(
                invalido.MessageId,
                mensajeMuerto.Valor.MessageId);

            // Estado final de las cuatro colecciones.
            Assert.Equal(
                150, (await ProductoAsync(Cuaderno)).Stock);

            Assert.Equal(
                40, (await ProductoAsync(Libro)).Stock);

            var movimientos = await MovimientosAsync();

            Assert.Equal(4, movimientos.Count);

            Assert.Equal(2, movimientos.Count(m =>
                m.Tipo == TipoMovimientoStock.Venta &&
                m.UsuarioId == 2));

            Assert.Equal(2, movimientos.Count(m =>
                m.Tipo == TipoMovimientoStock.Anulacion &&
                m.UsuarioId == 1));

            Assert.Equal(4L, await ContarProcesadosAsync());

            var eventos = await EventosAsync();

            Assert.Equal(4, eventos.Count);

            Assert.Single(eventos, e =>
                e.RoutingKey == RoutingKeysSaga.StockDescontado);

            Assert.Single(eventos, e =>
                e.RoutingKey == RoutingKeysSaga.StockRestaurado);

            Assert.Single(eventos, e =>
                e.RoutingKey == RoutingKeysSaga.StockRechazado);

            Assert.Single(eventos, e =>
                e.RoutingKey ==
                    RoutingKeysSaga.StockRestauracionFallida);

            Assert.Empty(
                await almacen.ObtenerPendientesAsync(10, ct));

            Assert.Null(
                canal.BasicGet(colaRespuestas, autoAck: true));
        }
        finally
        {
            await consumidor.StopAsync(CancellationToken.None);
        }
    }

    private sealed class ControlFallaOutbox
    {
        public bool Fallar { get; set; }
    }

    private sealed class OutboxConFalla(
        OutboxMongo real,
        ControlFallaOutbox control) : IOutbox
    {
        public async Task GuardarAsync(
            MensajeSalida mensaje,
            CancellationToken cancellationToken = default)
        {
            await real.GuardarAsync(
                mensaje, cancellationToken);

            if (control.Fallar)
            {
                throw new InvalidOperationException(
                    "Falla simulada después de insertar Outbox.");
            }
        }
    }
}


/// <summary>
/// Habilita la prueba únicamente cuando existen MongoDB,
/// RabbitMQ y un virtual host exclusivo para US-154.
/// </summary>
public sealed class SagaRabbitFactAttribute : FactAttribute
{
    public SagaRabbitFactAttribute()
    {
        var vhost = Environment.GetEnvironmentVariable(
            "US154_RABBIT_VHOST");

        if (Environment.GetEnvironmentVariable(
                "RABBITMQ_PRUEBAS") != "1" ||
            string.IsNullOrWhiteSpace(
                Environment.GetEnvironmentVariable(
                    MongoFactAttribute.Variable)) ||
            string.IsNullOrWhiteSpace(
                Environment.GetEnvironmentVariable(
                    "RabbitMQ__User")) ||
            string.IsNullOrWhiteSpace(
                Environment.GetEnvironmentVariable(
                    "RabbitMQ__Password")) ||
            vhost is null ||
            !vhost.StartsWith(
                "us154-pruebas-", StringComparison.Ordinal))
        {
            Skip = "Requiere MongoDB y un virtual host "
                + "RabbitMQ exclusivo para US-154.";
        }
    }
}
