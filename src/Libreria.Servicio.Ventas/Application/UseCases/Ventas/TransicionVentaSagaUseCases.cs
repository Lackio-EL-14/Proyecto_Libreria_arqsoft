using Libreria.Servicio.Ventas.Application.Factories;
using Libreria.Servicio.Ventas.Application.Models.Mensajeria;
using Libreria.Servicio.Ventas.Application.Models.Mensajeria.Eventos;
using Libreria.Servicio.Ventas.Application.Ports.Primary;
using Libreria.Servicio.Ventas.Application.Ports.Secondary;
using Libreria.Servicio.Ventas.Domain;
using Libreria.Servicio.Ventas.Domain.Entities;

namespace Libreria.Servicio.Ventas.Application.UseCases.Ventas;

/// <summary>
/// Algoritmo común de las respuestas de la saga: abre/participa en la transacción, bloquea la venta,
/// aplica la regla del dominio y persiste estado e historial. Las clases concretas definen la transición.
/// </summary>
public abstract class TransicionVentaSagaUseCase<TEvento> : ITransicionVentaSagaUseCase<TEvento>
    where TEvento : EventoSaga
{
    private readonly VentaRepositoryFactory _fabrica;
    private readonly IUnidadDeTrabajo _unidadDeTrabajo;
    private readonly IUsuarioActual _usuarioActual;

    protected TransicionVentaSagaUseCase(
        VentaRepositoryFactory fabrica,
        IUnidadDeTrabajo unidadDeTrabajo,
        IUsuarioActual usuarioActual)
    {
        _fabrica = fabrica;
        _unidadDeTrabajo = unidadDeTrabajo;
        _usuarioActual = usuarioActual;
    }

    public Task<Result> EjecutarAsync(
        TEvento evento,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(evento);
        if (_usuarioActual.UsuarioId is not int usuarioId || usuarioId <= 0)
            return Task.FromResult(Result.Error("El evento no identifica al usuario que inició la operación."));

        return _unidadDeTrabajo.EjecutarAsync(async ct =>
        {
            var repositorio = _fabrica.CrearRepositorio();
            var venta = await repositorio.ObtenerPorIdParaActualizarAsync(evento.VentaId, ct);
            if (venta is null)
                return Result.NoEncontrado("La venta indicada por el evento no existe.");

            var transicion = AplicarTransicion(venta, evento, usuarioId);
            if (transicion.IsError)
                return transicion;

            if (!await repositorio.ActualizarEstadoAsync(venta, ct))
            {
                return Result.Conflicto(nameof(Venta.Estado),
                    "La venta cambió de estado mientras se procesaba el evento.");
            }

            return await DespuesDePersistirAsync(venta, evento, usuarioId, ct);
        }, cancellationToken);
    }

    protected abstract Result AplicarTransicion(Venta venta, TEvento evento, int usuarioId);

    protected virtual Task<Result> DespuesDePersistirAsync(
        Venta venta,
        TEvento evento,
        int usuarioId,
        CancellationToken cancellationToken) =>
        Task.FromResult(Result.Success());
}

public sealed class CompletarVentaSagaUseCase : TransicionVentaSagaUseCase<StockDescontado>
{
    private readonly IOutbox _outbox;

    public CompletarVentaSagaUseCase(
        VentaRepositoryFactory fabrica,
        IUnidadDeTrabajo unidadDeTrabajo,
        IUsuarioActual usuarioActual,
        IOutbox outbox)
        : base(fabrica, unidadDeTrabajo, usuarioActual)
    {
        _outbox = outbox;
    }

    protected override Result AplicarTransicion(
        Venta venta,
        StockDescontado evento,
        int usuarioId) =>
        venta.Completar(usuarioId, evento.MessageId, evento.FechaUtc);

    protected override async Task<Result> DespuesDePersistirAsync(
        Venta venta,
        StockDescontado evento,
        int usuarioId,
        CancellationToken cancellationToken)
    {
        var completada = new VentaCompletada(
            Guid.NewGuid(),
            venta.VentaId,
            usuarioId,
            evento.NombreUsuario,
            DateTime.UtcNow,
            venta.Total,
            venta.ClienteId);
        await _outbox.GuardarAsync(
            MensajeSalida.Crear(RoutingKeysSaga.VentaCompletada, completada),
            cancellationToken);
        return Result.Success();
    }
}

public sealed class RechazarVentaSagaUseCase
    : TransicionVentaSagaUseCase<StockRechazado>
{
    public RechazarVentaSagaUseCase(
        VentaRepositoryFactory fabrica,
        IUnidadDeTrabajo unidadDeTrabajo,
        IUsuarioActual usuarioActual)
        : base(fabrica, unidadDeTrabajo, usuarioActual)
    {
    }

    protected override Result AplicarTransicion(
        Venta venta,
        StockRechazado evento,
        int usuarioId) =>
        venta.Rechazar(evento.Motivo, usuarioId, evento.MessageId, evento.FechaUtc);
}

public sealed class ConfirmarAnulacionVentaSagaUseCase
    : TransicionVentaSagaUseCase<StockRestaurado>
{
    public ConfirmarAnulacionVentaSagaUseCase(
        VentaRepositoryFactory fabrica,
        IUnidadDeTrabajo unidadDeTrabajo,
        IUsuarioActual usuarioActual)
        : base(fabrica, unidadDeTrabajo, usuarioActual)
    {
    }

    protected override Result AplicarTransicion(
        Venta venta,
        StockRestaurado evento,
        int usuarioId) =>
        venta.ConfirmarAnulacion(usuarioId, evento.MessageId, evento.FechaUtc);
}

public sealed class RegistrarRestauracionFallidaSagaUseCase
    : TransicionVentaSagaUseCase<StockRestauracionFallida>
{
    public RegistrarRestauracionFallidaSagaUseCase(
        VentaRepositoryFactory fabrica,
        IUnidadDeTrabajo unidadDeTrabajo,
        IUsuarioActual usuarioActual)
        : base(fabrica, unidadDeTrabajo, usuarioActual)
    {
    }

    protected override Result AplicarTransicion(
        Venta venta,
        StockRestauracionFallida evento,
        int usuarioId) =>
        venta.RegistrarRestauracionFallida(
            evento.Motivo,
            usuarioId,
            evento.MessageId,
            evento.FechaUtc);
}
