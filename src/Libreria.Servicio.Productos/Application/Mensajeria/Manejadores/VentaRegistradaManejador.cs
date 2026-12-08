using Libreria.Servicio.Productos.Application.Mensajeria.Eventos;
using Libreria.Servicio.Productos.Application.UseCases.Stock;
using Libreria.Servicio.Productos.Domain;

namespace Libreria.Servicio.Productos.Application.Mensajeria.Manejadores;

/// <summary>
/// Estrategia que atiende el evento venta.registrada.
/// </summary>
public sealed class VentaRegistradaManejador(
    ProcesarVentaRegistradaUseCase procesarVenta)
    : IManejadorEvento
{
    public string RoutingKey =>
        RoutingKeysSaga.VentaRegistrada;

    public Task<Result> ManejarAsync(
        MensajeSaga mensaje,
        CancellationToken cancellationToken)
    {
        var lineas = LectorLineasVenta.Leer(mensaje);

        return procesarVenta.EjecutarAsync(
            mensaje,
            lineas,
            cancellationToken);
    }
}
