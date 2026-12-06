using Libreria.Servicio.Productos.Domain;
using Libreria.Servicio.Productos.Domain.Entities;

namespace Libreria.Servicio.Productos.Application.Abstractions;

/// <summary>
/// Operaciones de stock de la saga.
/// Todas participan en la unidad de trabajo actual.
/// </summary>
public interface IStockRepository
{
    Task<IReadOnlyList<Producto>> ObtenerPorIdsAsync(
        IReadOnlyCollection<string> ids,
        CancellationToken cancellationToken = default);

    Task<bool> AplicarCambioAsync(
        string productoId,
        int cantidad,
        TipoMovimientoStock tipo,
        int usuarioId,
        DateTime fecha,
        CancellationToken cancellationToken = default);
}
