using Libreria.Servicio.Productos.Domain.Entities;

namespace Libreria.Servicio.Productos.Application.Abstractions;

public interface IHistoricoCostoRepository
{
    Task<Producto?> ObtenerProductoAsync(string id);

    Task<IReadOnlyList<HistoricoCosto>> ObtenerHistoricoAsync(
        string productoId);
}