using Libreria.Servicio.Productos.Application.Mensajeria.Eventos;
using Libreria.Servicio.Productos.Application.UseCases.Stock;
using Libreria.Servicio.Productos.Domain;

namespace Libreria.Servicio.Productos.Application.Mensajeria.Manejadores;

/// <summary>
/// Estrategia que atiende el evento
/// venta.anulacion_solicitada.
/// </summary>
public sealed class VentaAnulacionSolicitadaManejador(
    ProcesarVentaAnulacionUseCase procesarAnulacion)
    : IManejadorEvento
{
    public string RoutingKey =>
        RoutingKeysSaga.VentaAnulacionSolicitada;

    public Task<Result> ManejarAsync(
        MensajeSaga mensaje,
        CancellationToken cancellationToken)
    {
        var lineas = LectorLineasVenta.Leer(mensaje);

        return procesarAnulacion.EjecutarAsync(
            mensaje,
            lineas,
            cancellationToken);
    }
}
