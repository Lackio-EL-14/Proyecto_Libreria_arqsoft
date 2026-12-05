using Libreria.Servicio.Productos.Application.Models.Productos;
using Libreria.Servicio.Productos.Domain.Entities;

namespace Libreria.Servicio.Productos.Application.Abstractions;

public interface IProductoRepository : ICrudRepository<Producto>
{
    Task<IReadOnlyList<Producto>> BuscarDisponiblesAsync(
        string termino);

    Task<IReadOnlyList<Producto>> ObtenerPorIdsAsync(
        IReadOnlyCollection<string> ids);

    Task ActualizarCategoriaEmbebidaAsync(
        string categoriaId,
        string nuevoNombre);

    Task ActualizarMarcaEmbebidaAsync(
        string marcaId,
        string nuevoNombre);

    Task<IReadOnlyList<Producto>> ObtenerFiltradasAsync(
        string? busqueda,
        string? categoriaId,
        string? marcaId,
        bool? estado,
        OrdenProductos orden = OrdenProductos.Nombre,
        bool descendente = false);
}
