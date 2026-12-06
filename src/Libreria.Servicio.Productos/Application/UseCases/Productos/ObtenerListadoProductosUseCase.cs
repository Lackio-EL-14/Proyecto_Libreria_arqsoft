using Libreria.Servicio.Productos.Application.Abstractions;
using Libreria.Servicio.Productos.Application.Models.Productos;

namespace Libreria.Servicio.Productos.Application.UseCases.Productos;

public sealed class ObtenerListadoProductosUseCase
{
    private readonly IProductoRepository _productos;
    private readonly ICatalogoProductoRepository _catalogos;

    public ObtenerListadoProductosUseCase(
        IProductoRepository productos,
        ICatalogoProductoRepository catalogos)
    {
        _productos = productos;
        _catalogos = catalogos;
    }

    public async Task<ProductoListado> EjecutarAsync(
        string? busqueda = null,
        string? categoriaId = null,
        string? marcaId = null,
        bool? estado = null,
        OrdenProductos orden = OrdenProductos.Nombre,
        bool descendente = false)
    {
        var productos =
            await _productos.ObtenerFiltradasAsync(
                busqueda,
                categoriaId,
                marcaId,
                estado,
                orden,
                descendente);

        var categorias =
            await _catalogos.ObtenerCategoriasActivasAsync();

        var marcas =
            await _catalogos.ObtenerMarcasActivasAsync();

        var items = productos
            .Select(producto => new ProductoListItem(
                producto.Id,
                producto.Nombre,
                producto.Stock,
                producto.PrecioVenta,
                producto.CostoAdquisicionActual,
                producto.Categoria.Id,
                producto.Categoria.Nombre,
                producto.Marca.Id,
                producto.Marca.Nombre,
                producto.EsPerecedero,
                producto.Estado))
            .ToList();

        return new ProductoListado(
            items,
            categorias
                .Select(categoria =>
                    new CategoriaProductoOption(
                        categoria.Id,
                        categoria.Nombre))
                .ToList(),
            marcas
                .Select(marca =>
                    new MarcaProductoOption(
                        marca.Id,
                        marca.Nombre))
                .ToList());
    }
}