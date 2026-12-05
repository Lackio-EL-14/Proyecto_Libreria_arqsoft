using Libreria.Servicio.Productos.Application.Abstractions;
using Libreria.Servicio.Productos.Application.Mensajeria.Eventos;
using Libreria.Servicio.Productos.Application.Models.Stock;
using Libreria.Servicio.Productos.Domain;

namespace Libreria.Servicio.Productos.Application.UseCases.Stock;

/// <summary>
/// Restaura el stock de todas las líneas de una venta
/// anulada dentro de una sola transacción.
/// </summary>
public sealed class RestaurarStockVentaUseCase(
    IStockRepository stock,
    IMovimientoStockRepository movimientos,
    IUnidadDeTrabajo unidadDeTrabajo,
    IUsuarioActual usuarioActual)
{
    public Task<ResultadoStock> EjecutarAsync(
        int ventaId,
        Guid messageId,
        IReadOnlyList<LineaEvento>? lineas,
        CancellationToken cancellationToken = default) =>
        OperacionStockVenta.EjecutarAsync(
            stock,
            movimientos,
            unidadDeTrabajo,
            usuarioActual,
            ventaId,
            messageId,
            lineas,
            TipoMovimientoStock.Anulacion,
            cancellationToken);
}
