using System.Text;
using Libreria.Servicio.Productos.Application.Mensajeria;
using Libreria.Servicio.Productos.Application.Mensajeria.Eventos;
using Libreria.Servicio.Productos.Domain;
using Libreria.Servicio.Productos.Infrastructure.Mensajeria;
using Libreria.Servicio.Productos.Infrastructure.Transacciones;
using Libreria.Servicio.Productos.Tests.Integracion;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using MongoDB.Bson;
using MongoDB.Driver;
using RabbitMQ.Client;

namespace Libreria.Servicio.Productos.Tests.Mensajeria;

/// <summary>
/// US-145 contra MongoDB (replica set <c>rs0</c>) y RabbitMQ reales: el evento se guarda en la misma
/// transacción que el cambio de stock (commit juntos, rollback juntos) y, si RabbitMQ no está, espera en el
/// outbox hasta que vuelve. Cada prueba usa una base desechable que se borra al terminar.
/// </summary>
public sealed class OutboxMongoTests : IAsyncLifetime
{
    private readonly string _nombreBase = $"pruebas_outbox_{Guid.NewGuid():N}";
    private MongoClient _cliente = null!;
    private IMongoDatabase _base = null!;

    public Task InitializeAsync()
    {
        var cadena = Environment.GetEnvironmentVariable(MongoFactAttribute.Variable);
        if (!string.IsNullOrEmpty(cadena))
        {
            _cliente = new MongoClient(cadena);
            _base = _cliente.GetDatabase(_nombreBase);
        }

        return Task.CompletedTask;
    }

    public async Task DisposeAsync()
    {
        if (_cliente is not null)
        {
            await _cliente.DropDatabaseAsync(_nombreBase);
        }
    }

    [MongoFact]
    public async Task El_cambio_de_stock_y_su_evento_se_confirman_juntos()
    {
        var messageId = Guid.NewGuid();

        var resultado = await EnUnidadDeTrabajoAsync(async (sesion, outbox, ct) =>
        {
            await DescontarStockDePruebaAsync(sesion, ct);
            await outbox.GuardarAsync(Evento(messageId), ct);
            return Result.Success();
        });

        Assert.True(resultado.IsSuccess);
        Assert.Equal(7, await StockDePruebaAsync());
        Assert.Equal(1, await ContarEventosAsync(messageId));
    }

    [MongoFact]
    public async Task Si_el_caso_de_uso_devuelve_error_no_queda_ni_el_cambio_ni_el_evento()
    {
        var messageId = Guid.NewGuid();

        var resultado = await EnUnidadDeTrabajoAsync(async (sesion, outbox, ct) =>
        {
            await DescontarStockDePruebaAsync(sesion, ct);
            await outbox.GuardarAsync(Evento(messageId), ct);
            return Result.Error("Stock insuficiente.");
        });

        Assert.True(resultado.IsError);
        Assert.Equal(10, await StockDePruebaAsync());
        Assert.Equal(0, await ContarEventosAsync(messageId));
    }

    [MongoFact]
    public async Task Si_algo_lanza_a_mitad_de_camino_no_queda_ni_el_cambio_ni_el_evento()
    {
        var messageId = Guid.NewGuid();

        await Assert.ThrowsAsync<InvalidOperationException>(() => EnUnidadDeTrabajoAsync<Result>(async (sesion, outbox, ct) =>
        {
            await DescontarStockDePruebaAsync(sesion, ct);
            await outbox.GuardarAsync(Evento(messageId), ct);
            throw new InvalidOperationException("Falla inesperada.");
        }));

        Assert.Equal(10, await StockDePruebaAsync());
        Assert.Equal(0, await ContarEventosAsync(messageId));
    }

    [MongoFact]
    public async Task Con_RabbitMQ_caido_el_evento_espera_en_el_outbox_y_al_volver_se_publica_solo()
    {
        if (new RabbitFactAttribute().Skip is not null)
        {
            return;
        }

        var messageId = Guid.NewGuid();
        var routingKey = $"prueba.outbox.{Guid.NewGuid():N}";
        var cola = $"pruebas.outbox.{Guid.NewGuid():N}";
        using var conexionReal = new ConexionRabbitMq(Opciones(puerto: 5672));
        using (var canal = conexionReal.Obtener().CreateModel())
        {
            TopologiaSaga.DeclararExchanges(canal, TopologiaSaga.ExchangePorDefecto);
            canal.QueueDeclare(cola, durable: false, exclusive: false, autoDelete: true);
            canal.QueueBind(cola, TopologiaSaga.ExchangePorDefecto, routingKey);
        }

        try
        {
            await EnUnidadDeTrabajoAsync(async (_, outbox, ct) =>
            {
                await outbox.GuardarAsync(new MensajeSalida(messageId, routingKey, Evento(messageId).ContenidoJson), ct);
                return Result.Success();
            });

            // RabbitMQ "caído": nada escucha en el puerto 1.
            using (var conexionCaida = new ConexionRabbitMq(Opciones(puerto: 1)))
            using (var publicadorCaido = new RabbitMqEventPublisher(conexionCaida, Opciones(puerto: 1)))
            {
                await Procesador(publicadorCaido).ProcesarLoteAsync(CancellationToken.None);
            }

            var pendiente = await EventoAsync(messageId);
            Assert.Null(pendiente.FechaPublicacion);
            Assert.Equal(1, pendiente.Intentos);
            Assert.False(string.IsNullOrEmpty(pendiente.UltimoError));

            // RabbitMQ vuelve: el siguiente lote lo publica y llega a la cola.
            using (var publicador = new RabbitMqEventPublisher(conexionReal, Opciones(puerto: 5672)))
            {
                await Procesador(publicador).ProcesarLoteAsync(CancellationToken.None);
            }

            Assert.NotNull((await EventoAsync(messageId)).FechaPublicacion);
            using var lectura = conexionReal.Obtener().CreateModel();
            var recibido = lectura.BasicGet(cola, autoAck: true);
            Assert.NotNull(recibido);
            Assert.Equal(messageId.ToString("D"), recibido.BasicProperties.MessageId);
            Assert.Contains(messageId.ToString(), Encoding.UTF8.GetString(recibido.Body.Span));
        }
        finally
        {
            using var canal = conexionReal.Obtener().CreateModel();
            canal.QueueDelete(cola);
        }
    }

    private ProcesadorOutbox Procesador(RabbitMqEventPublisher publicador) =>
        new(new AlmacenOutboxMongo(_base), publicador, NullLogger<ProcesadorOutbox>.Instance);

    private static IOptions<OpcionesRabbitMq> Opciones(int puerto) => Options.Create(new OpcionesRabbitMq
    {
        Host = "localhost",
        Port = puerto,
        User = Environment.GetEnvironmentVariable("RabbitMQ__User") ?? "sin-usuario",
        Password = Environment.GetEnvironmentVariable("RabbitMQ__Password") ?? "sin-clave"
    });

    private static MensajeSalida Evento(Guid messageId) =>
        MensajeSalida.Crear(RoutingKeysSaga.StockDescontado, new StockDescontado(messageId, 4, 2, "vendedor", DateTime.UtcNow));

    private async Task<T> EnUnidadDeTrabajoAsync<T>(
        Func<SesionMongo, OutboxMongo, CancellationToken, Task<T>> operacion)
        where T : Result
    {
        // La colección de prueba y la de outbox existen antes de la transacción, como en producción.
        await _base.GetCollection<BsonDocument>("stock_prueba").UpdateOneAsync(
            Builders<BsonDocument>.Filter.Eq("_id", "producto"),
            Builders<BsonDocument>.Update.SetOnInsert("stock", 10),
            new UpdateOptions { IsUpsert = true });
        await new AlmacenOutboxMongo(_base).ObtenerPendientesAsync(1, CancellationToken.None);

        await using var sesion = new SesionMongo(_cliente);
        var outbox = new OutboxMongo(sesion, _base);
        return await new UnidadDeTrabajoMongo(sesion).EjecutarAsync(ct => operacion(sesion, outbox, ct));
    }

    private Task DescontarStockDePruebaAsync(SesionMongo sesion, CancellationToken ct) =>
        _base.GetCollection<BsonDocument>("stock_prueba").UpdateOneAsync(
            sesion.Sesion,
            Builders<BsonDocument>.Filter.Eq("_id", "producto"),
            Builders<BsonDocument>.Update.Inc("stock", -3),
            cancellationToken: ct);

    private async Task<int> StockDePruebaAsync() =>
        (await _base.GetCollection<BsonDocument>("stock_prueba")
            .Find(Builders<BsonDocument>.Filter.Eq("_id", "producto")).FirstAsync())["stock"].AsInt32;

    private async Task<long> ContarEventosAsync(Guid messageId) =>
        await _base.GetCollection<DocumentoOutbox>(DocumentoOutbox.Coleccion)
            .CountDocumentsAsync(documento => documento.MessageId == messageId.ToString("D"));

    private Task<DocumentoOutbox> EventoAsync(Guid messageId) =>
        _base.GetCollection<DocumentoOutbox>(DocumentoOutbox.Coleccion)
            .Find(documento => documento.MessageId == messageId.ToString("D")).FirstAsync();
}
