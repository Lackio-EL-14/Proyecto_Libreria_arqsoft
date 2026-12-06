using System.Reflection;
using System.Text.Json;
using Libreria.Servicio.Ventas.Application.Factories;
using Libreria.Servicio.Ventas.Application.Manejadores;
using Libreria.Servicio.Ventas.Application.Models.Mensajeria;
using Libreria.Servicio.Ventas.Application.Models.Mensajeria.Eventos;
using Libreria.Servicio.Ventas.Application.Models.Ventas;
using Libreria.Servicio.Ventas.Application.Ports.Secondary;
using Libreria.Servicio.Ventas.Application.UseCases.Ventas;
using Libreria.Servicio.Ventas.Domain;
using Libreria.Servicio.Ventas.Domain.Entities;

namespace Libreria.Servicio.Ventas.Tests.Mensajeria;

public sealed class ManejadoresRespuestaStockTests
{
    private static readonly DateTime FechaEvento =
        new(2026, 12, 3, 18, 0, 0, DateTimeKind.Utc);

    [Fact]
    public async Task Stock_descontado_completa_registra_historial_y_guarda_evento_en_outbox()
    {
        var escenario = new Escenario(CrearVentaPendiente());
        var evento = new StockDescontado(
            Guid.NewGuid(), 40, 7, "cesar", FechaEvento);
        var manejador = new StockDescontadoManejador(
            new CompletarVentaSagaUseCase(
                escenario.Fabrica,
                escenario.UnidadDeTrabajo,
                escenario.Usuario,
                escenario.Outbox));

        var resultado = await manejador.ManejarAsync(
            Mensaje(RoutingKeysSaga.StockDescontado, evento),
            CancellationToken.None);

        Assert.True(resultado.IsSuccess);
        Assert.Equal(EstadoVenta.Completada, escenario.Venta.Estado);
        Assert.Equal(7, escenario.Venta.UsuarioModificacionId);
        Assert.Equal(FechaEvento, escenario.Venta.FechaModificacion);
        Assert.Equal(evento.MessageId, escenario.Venta.Historial[^1].MessageId);
        Assert.Equal(1, escenario.Repositorio.Actualizaciones);
        var salida = Assert.Single(escenario.Outbox.Mensajes);
        Assert.Equal(RoutingKeysSaga.VentaCompletada, salida.RoutingKey);
        var publicado = JsonSerializer.Deserialize<VentaCompletada>(
            salida.ContenidoJson,
            new JsonSerializerOptions(JsonSerializerDefaults.Web));
        Assert.Equal(40, publicado!.VentaId);
        Assert.Equal(7, publicado.UsuarioId);
        Assert.Equal(20m, publicado.Total);
        Assert.Equal(10, publicado.ClienteId);
    }

    [Fact]
    public async Task Stock_rechazado_guarda_motivo_normalizado_y_no_publica_otro_evento()
    {
        var escenario = new Escenario(CrearVentaPendiente());
        var evento = new StockRechazado(
            Guid.NewGuid(),
            40,
            7,
            "cesar",
            FechaEvento,
            "  Stock   insuficiente  ",
            ["000000000000000000000001"]);
        var manejador = new StockRechazadoManejador(
            new RechazarVentaSagaUseCase(
                escenario.Fabrica,
                escenario.UnidadDeTrabajo,
                escenario.Usuario));

        var resultado = await manejador.ManejarAsync(
            Mensaje(RoutingKeysSaga.StockRechazado, evento),
            CancellationToken.None);

        Assert.True(resultado.IsSuccess);
        Assert.Equal(EstadoVenta.Rechazada, escenario.Venta.Estado);
        Assert.Equal("Stock insuficiente", escenario.Venta.MotivoRechazo);
        Assert.Empty(escenario.Outbox.Mensajes);
    }

    [Fact]
    public async Task Stock_restaurado_confirma_la_anulacion()
    {
        var escenario = new Escenario(CrearVentaAnulando());
        var evento = new StockRestaurado(
            Guid.NewGuid(), 40, 7, "cesar", FechaEvento);
        var manejador = new StockRestauradoManejador(
            new ConfirmarAnulacionVentaSagaUseCase(
                escenario.Fabrica,
                escenario.UnidadDeTrabajo,
                escenario.Usuario));

        var resultado = await manejador.ManejarAsync(
            Mensaje(RoutingKeysSaga.StockRestaurado, evento),
            CancellationToken.None);

        Assert.True(resultado.IsSuccess);
        Assert.Equal(EstadoVenta.Anulada, escenario.Venta.Estado);
        Assert.Equal(FechaEvento, escenario.Venta.FechaAnulacion);
        Assert.Equal(7, escenario.Venta.UsuarioAnulacionId);
    }

    [Fact]
    public async Task Restauracion_fallida_vuelve_a_completada_con_el_motivo()
    {
        var escenario = new Escenario(CrearVentaAnulando());
        var evento = new StockRestauracionFallida(
            Guid.NewGuid(),
            40,
            7,
            "cesar",
            FechaEvento,
            "  No se pudo restaurar todo el stock  ",
            ["000000000000000000000001"]);
        var manejador = new StockRestauracionFallidaManejador(
            new RegistrarRestauracionFallidaSagaUseCase(
                escenario.Fabrica,
                escenario.UnidadDeTrabajo,
                escenario.Usuario));

        var resultado = await manejador.ManejarAsync(
            Mensaje(RoutingKeysSaga.StockRestauracionFallida, evento),
            CancellationToken.None);

        Assert.True(resultado.IsSuccess);
        Assert.Equal(EstadoVenta.Completada, escenario.Venta.Estado);
        Assert.Equal("No se pudo restaurar todo el stock", escenario.Venta.MotivoRechazo);
    }

    [Fact]
    public async Task Transicion_invalida_devuelve_conflicto_sin_actualizar_ni_publicar()
    {
        var venta = CrearVentaPendiente();
        Assert.True(venta.Completar(7, Guid.NewGuid()).IsSuccess);
        var escenario = new Escenario(venta);
        var manejador = new StockDescontadoManejador(
            new CompletarVentaSagaUseCase(
                escenario.Fabrica,
                escenario.UnidadDeTrabajo,
                escenario.Usuario,
                escenario.Outbox));

        var resultado = await manejador.ManejarAsync(
            Mensaje(RoutingKeysSaga.StockDescontado, new StockDescontado(
                Guid.NewGuid(), 40, 7, "cesar", FechaEvento)),
            CancellationToken.None);

        Assert.True(resultado.IsError);
        Assert.Equal(TipoError.Conflicto, resultado.Tipo);
        Assert.Equal(0, escenario.Repositorio.Actualizaciones);
        Assert.Empty(escenario.Outbox.Mensajes);
    }

    [Fact]
    public async Task Evento_con_forma_incorrecta_devuelve_validacion_sin_lanzar()
    {
        var escenario = new Escenario(CrearVentaPendiente());
        var manejador = new StockRechazadoManejador(
            new RechazarVentaSagaUseCase(
                escenario.Fabrica,
                escenario.UnidadDeTrabajo,
                escenario.Usuario));
        var json = $$"""
            {
              "messageId": "{{Guid.NewGuid()}}",
              "ventaId": 40,
              "usuarioId": 7,
              "nombreUsuario": "cesar",
              "fechaUtc": "2026-12-03T18:00:00Z",
              "motivo": { "invalido": true },
              "productosConProblema": []
            }
            """;
        var mensaje = MensajeSaga.Crear(RoutingKeysSaga.StockRechazado, json).Valor;

        var resultado = await manejador.ManejarAsync(mensaje, CancellationToken.None);

        Assert.True(resultado.IsError);
        Assert.Equal(TipoError.Validacion, resultado.Tipo);
        Assert.Equal(0, escenario.Repositorio.Actualizaciones);
    }

    private static MensajeSaga Mensaje(string routingKey, EventoSaga evento)
    {
        var salida = MensajeSalida.Crear(routingKey, evento);
        return MensajeSaga.Crear(routingKey, salida.ContenidoJson).Valor;
    }

    private static Venta CrearVentaPendiente()
    {
        var detalle = DetalleVenta.Crear(
            "000000000000000000000001", "Cuaderno", 1, 20m, 15m).Valor;
        var venta = Venta.Crear(
            Guid.NewGuid(), 10, "1234567", "Cliente", [detalle], "CC", 7).Valor;
        typeof(Venta).GetProperty(nameof(Venta.VentaId), BindingFlags.Instance | BindingFlags.Public)!
            .SetValue(venta, 40);
        return venta;
    }

    private static Venta CrearVentaAnulando()
    {
        var venta = CrearVentaPendiente();
        Assert.True(venta.Completar(7, Guid.NewGuid()).IsSuccess);
        Assert.True(venta.SolicitarAnulacion(
            "Solicitud de anulación válida", 7).IsSuccess);
        return venta;
    }

    private sealed class Escenario
    {
        public Escenario(Venta venta)
        {
            Venta = venta;
            Repositorio = new RepositorioFalso(venta);
            Fabrica = new FabricaFalsa(Repositorio);
        }

        public Venta Venta { get; }
        public RepositorioFalso Repositorio { get; }
        public VentaRepositoryFactory Fabrica { get; }
        public UnidadDeTrabajoFalsa UnidadDeTrabajo { get; } = new();
        public UsuarioFalso Usuario { get; } = new();
        public OutboxFalso Outbox { get; } = new();
    }

    private sealed class FabricaFalsa(IVentaRepository repositorio) : VentaRepositoryFactory
    {
        public override IVentaRepository CrearRepositorio() => repositorio;
    }

    private sealed class RepositorioFalso(Venta venta) : IVentaRepository
    {
        public int Actualizaciones { get; private set; }

        public Task<Venta?> ObtenerPorIdParaActualizarAsync(
            int ventaId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<Venta?>(venta.VentaId == ventaId ? venta : null);

        public Task<bool> ActualizarEstadoAsync(
            Venta entidad,
            CancellationToken cancellationToken = default)
        {
            Actualizaciones++;
            return Task.FromResult(true);
        }

        public Task<Venta?> ObtenerPorIdAsync(int ventaId, CancellationToken cancellationToken = default) =>
            Task.FromResult<Venta?>(venta.VentaId == ventaId ? venta : null);

        public Task<Venta?> ObtenerPorSolicitudIdAsync(Guid solicitudId, CancellationToken cancellationToken = default) =>
            Task.FromResult<Venta?>(venta.SolicitudId == solicitudId ? venta : null);

        public Task<Venta?> ObtenerPorSolicitudIdParaCrearAsync(
            Guid solicitudId,
            CancellationToken cancellationToken = default) =>
            ObtenerPorSolicitudIdAsync(solicitudId, cancellationToken);

        public Task<int> CrearAsync(Venta entidad, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<VentaResumen>> ListarAsync(
            FiltroVentas filtro,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }

    private sealed class UnidadDeTrabajoFalsa : IUnidadDeTrabajo
    {
        public Task<TResultado> EjecutarAsync<TResultado>(
            Func<CancellationToken, Task<TResultado>> operacion,
            CancellationToken cancellationToken = default)
            where TResultado : Result =>
            operacion(cancellationToken);
    }

    private sealed class UsuarioFalso : IUsuarioActual
    {
        public int? UsuarioId => 7;
        public string? NombreUsuario => "cesar";
        public string? Iniciales => "CC";
    }

    private sealed class OutboxFalso : IOutbox
    {
        public List<MensajeSalida> Mensajes { get; } = [];

        public Task GuardarAsync(
            MensajeSalida mensaje,
            CancellationToken cancellationToken = default)
        {
            Mensajes.Add(mensaje);
            return Task.CompletedTask;
        }
    }
}
