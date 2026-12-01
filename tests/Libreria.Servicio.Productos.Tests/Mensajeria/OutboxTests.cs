using System.Text.Json;
using Libreria.Servicio.Productos.Application.Mensajeria;
using Libreria.Servicio.Productos.Application.Mensajeria.Eventos;
using Libreria.Servicio.Productos.Application.Abstractions;
using Libreria.Servicio.Productos.Infrastructure.Transacciones;
using Libreria.Servicio.Productos.Infrastructure.Mensajeria;
using Microsoft.Extensions.Logging.Abstractions;
using MongoDB.Driver;

namespace Libreria.Servicio.Productos.Tests.Mensajeria;

/// <summary>US-145: patrón Outbox de Productos sin base de datos ni broker (dobles de prueba).</summary>
public sealed class OutboxTests
{
    [Fact]
    public async Task Publica_los_pendientes_en_orden_y_marca_cada_uno()
    {
        var almacen = new AlmacenOutboxFalso(3);
        var publicador = new PublicadorFalso();

        var publicados = await new ProcesadorOutbox(almacen, publicador, NullLogger<ProcesadorOutbox>.Instance)
            .ProcesarLoteAsync(CancellationToken.None);

        Assert.Equal(3, publicados);
        Assert.Equal(almacen.Pendientes.Select(p => p.MessageId), publicador.Publicados.Select(m => m.MessageId));
        Assert.Equal(["1", "2", "3"], almacen.Publicados);
        Assert.Empty(almacen.Fallas);
    }

    [Fact]
    public async Task Ante_una_falla_cuenta_el_intento_y_corta_el_lote_para_no_publicar_fuera_de_orden()
    {
        var almacen = new AlmacenOutboxFalso(3);
        var publicador = new PublicadorFalso { FallarEn = 2 };

        var publicados = await new ProcesadorOutbox(almacen, publicador, NullLogger<ProcesadorOutbox>.Instance)
            .ProcesarLoteAsync(CancellationToken.None);

        Assert.Equal(1, publicados);
        Assert.Equal(["1"], almacen.Publicados);
        var falla = Assert.Single(almacen.Fallas);
        Assert.Equal("2", falla.Id);
        Assert.Contains("RabbitMQ no responde", falla.Error);
    }

    [Fact]
    public async Task Sin_pendientes_no_publica_nada()
    {
        var publicador = new PublicadorFalso();

        var publicados = await new ProcesadorOutbox(new AlmacenOutboxFalso(0), publicador, NullLogger<ProcesadorOutbox>.Instance)
            .ProcesarLoteAsync(CancellationToken.None);

        Assert.Equal(0, publicados);
        Assert.Empty(publicador.Publicados);
    }

    [Fact]
    public async Task El_outbox_fuera_de_una_transaccion_lanza()
    {
        // Cliente sin servidor: la prueba falla si el outbox intentara escribir.
        var cliente = new MongoClient("mongodb://127.0.0.1:1/?serverSelectionTimeoutMS=500");
        var outbox = new OutboxMongo(new SesionMongo(cliente), cliente.GetDatabase("sin_uso"));

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            outbox.GuardarAsync(new MensajeSalida(Guid.NewGuid(), RoutingKeysSaga.StockDescontado, "{}")));

        Assert.Contains("dentro de una transacción", error.Message);
    }

    [Fact]
    public void MensajeSalida_serializa_el_evento_del_contrato_en_camelCase_con_sus_campos_propios()
    {
        var messageId = Guid.NewGuid();
        var evento = new VentaRegistrada(
            messageId, 4, 2, "vendedor", new DateTime(2026, 12, 4, 14, 0, 0, DateTimeKind.Utc),
            [new LineaEvento("6750d0000000000000000001", 10), new LineaEvento("6750d0000000000000000003", 2)]);

        var mensaje = MensajeSalida.Crear(RoutingKeysSaga.VentaRegistrada, evento);

        Assert.Equal(messageId, mensaje.MessageId);
        Assert.Equal("venta.registrada", mensaje.RoutingKey);
        using var json = JsonDocument.Parse(mensaje.ContenidoJson);
        var raiz = json.RootElement;
        Assert.Equal(messageId, raiz.GetProperty("messageId").GetGuid());
        Assert.Equal(4, raiz.GetProperty("ventaId").GetInt32());
        Assert.Equal(2, raiz.GetProperty("usuarioId").GetInt32());
        Assert.Equal("vendedor", raiz.GetProperty("nombreUsuario").GetString());
        Assert.Equal(2, raiz.GetProperty("lineas").GetArrayLength());
        Assert.Equal("6750d0000000000000000001", raiz.GetProperty("lineas")[0].GetProperty("productoId").GetString());

        // Y lo que sale lo puede leer el consumidor (MensajeSaga valida el mismo contrato).
        Assert.True(MensajeSaga.Crear(mensaje.RoutingKey, mensaje.ContenidoJson).IsSuccess);
    }

    [Fact]
    public void Un_evento_sin_MessageId_no_se_puede_enviar()
    {
        var evento = new StockDescontado(Guid.Empty, 4, 2, "vendedor", DateTime.UtcNow);

        Assert.Throws<ArgumentException>(() => MensajeSalida.Crear(RoutingKeysSaga.StockDescontado, evento));
    }

    private sealed class AlmacenOutboxFalso : IAlmacenOutbox
    {
        public AlmacenOutboxFalso(int cantidad)
        {
            Pendientes = Enumerable.Range(1, cantidad)
                .Select(i => new PendienteOutbox(i.ToString(), Guid.NewGuid(), RoutingKeysSaga.StockDescontado, "{}", 0))
                .ToList();
        }

        public List<PendienteOutbox> Pendientes { get; }
        public List<string> Publicados { get; } = [];
        public List<(string Id, string Error)> Fallas { get; } = [];

        public Task<IReadOnlyList<PendienteOutbox>> ObtenerPendientesAsync(int maximo, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<PendienteOutbox>>(Pendientes.Take(maximo).ToList());

        public Task MarcarPublicadoAsync(string id, CancellationToken cancellationToken)
        {
            Publicados.Add(id);
            return Task.CompletedTask;
        }

        public Task RegistrarFallaAsync(string id, string error, CancellationToken cancellationToken)
        {
            Fallas.Add((id, error));
            return Task.CompletedTask;
        }
    }

    private sealed class PublicadorFalso : IEventPublisher
    {
        public List<MensajeSalida> Publicados { get; } = [];

        /// <summary>Número de llamada (1, 2…) en la que falla.</summary>
        public int? FallarEn { get; init; }

        public Task PublicarAsync(MensajeSalida mensaje, CancellationToken cancellationToken = default)
        {
            if (FallarEn == Publicados.Count + 1)
            {
                throw new InvalidOperationException("RabbitMQ no responde.");
            }

            Publicados.Add(mensaje);
            return Task.CompletedTask;
        }
    }

}
