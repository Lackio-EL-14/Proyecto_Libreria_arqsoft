using Libreria.Servicio.Ventas.Application.Factories;
using Libreria.Servicio.Ventas.Application.Models.Mensajeria;
using Libreria.Servicio.Ventas.Application.Models.Mensajeria.Eventos;
using Libreria.Servicio.Ventas.Application.Models.Ventas;
using Libreria.Servicio.Ventas.Application.Ports.Primary;
using Libreria.Servicio.Ventas.Application.Ports.Secondary;
using Libreria.Servicio.Ventas.Domain;
using Libreria.Servicio.Ventas.Domain.Entities;

namespace Libreria.Servicio.Ventas.Application.UseCases.Ventas;

/// <summary>
/// Inicia la anulación coreografiada: Venta e Historial cambian junto con el evento del Outbox.
/// Productos restaurará el stock y responderá con stock.restaurado o stock.restauracion_fallida.
/// </summary>
public sealed class AnularVentaUseCase : IAnularVentaUseCase
{
    private readonly VentaRepositoryFactory _fabrica;
    private readonly IUnidadDeTrabajo _unidadDeTrabajo;
    private readonly IOutbox _outbox;
    private readonly IUsuarioActual _usuarioActual;

    public AnularVentaUseCase(
        VentaRepositoryFactory fabrica,
        IUnidadDeTrabajo unidadDeTrabajo,
        IOutbox outbox,
        IUsuarioActual usuarioActual)
    {
        _fabrica = fabrica;
        _unidadDeTrabajo = unidadDeTrabajo;
        _outbox = outbox;
        _usuarioActual = usuarioActual;
    }

    public Task<Result<VentaAnulacionIniciada>> EjecutarAsync(
        int ventaId,
        AnularVentaInput? input,
        CancellationToken cancellationToken = default)
    {
        if (ventaId <= 0)
        {
            return Task.FromResult(Result<VentaAnulacionIniciada>.Fallo(
                Result.Validacion(nameof(ventaId), "El identificador de la venta no es válido.")));
        }
        if (input is null)
        {
            return Task.FromResult(Result<VentaAnulacionIniciada>.Fallo(
                Result.Validacion(nameof(input), "Debe indicar el motivo de la anulación.")));
        }
        if (_usuarioActual.UsuarioId is not int usuarioId || usuarioId <= 0)
        {
            return Task.FromResult(Result<VentaAnulacionIniciada>.Fallo(
                Result.Validacion(nameof(IUsuarioActual.UsuarioId),
                    "No se pudo identificar al usuario que solicita la anulación.")));
        }

        return _unidadDeTrabajo.EjecutarAsync(async ct =>
        {
            var repositorio = _fabrica.CrearRepositorio();
            var venta = await repositorio.ObtenerPorIdParaActualizarAsync(ventaId, ct);
            if (venta is null)
            {
                return Result<VentaAnulacionIniciada>.Fallo(
                    Result.NoEncontrado("La venta no existe."));
            }

            var transicion = venta.SolicitarAnulacion(input.Motivo, usuarioId);
            if (transicion.IsError)
                return Result<VentaAnulacionIniciada>.Fallo(transicion);

            if (!await repositorio.ActualizarEstadoAsync(venta, ct))
            {
                return Result<VentaAnulacionIniciada>.Fallo(
                    Result.Conflicto(nameof(Venta.Estado),
                        "La venta cambió de estado mientras se solicitaba su anulación."));
            }

            var evento = new VentaAnulacionSolicitada(
                Guid.NewGuid(),
                venta.VentaId,
                usuarioId,
                _usuarioActual.NombreUsuario ?? string.Empty,
                venta.FechaModificacion ?? DateTime.UtcNow,
                venta.Detalles.Select(linea =>
                    new LineaEvento(linea.ProductoId, linea.Cantidad)).ToArray());
            await _outbox.GuardarAsync(
                MensajeSalida.Crear(RoutingKeysSaga.VentaAnulacionSolicitada, evento),
                ct);

            return Result<VentaAnulacionIniciada>.Exito(
                new VentaAnulacionIniciada(venta.VentaId, venta.Estado.ToString()));
        }, cancellationToken);
    }
}
