using Libreria.Servicio.Productos.Application.Abstractions;
using Libreria.Servicio.Productos.Domain;
using Libreria.Servicio.Productos.Application.Models.Productos;

namespace Libreria.Servicio.Productos.Application.UseCases.Productos;

public sealed class ObtenerProductoEdicionUseCase
{
    private readonly IProductoRepository _productos;
    private readonly ICatalogoProductoRepository _catalogos;

    public ObtenerProductoEdicionUseCase(
        IProductoRepository productos,
        ICatalogoProductoRepository catalogos)
    {
        _productos = productos;
        _catalogos = catalogos;
    }

    public async Task<Result<ProductoEdicion>> EjecutarAsync(
        string id)
    {
        if (!IdentificadorMongo.EsValido(id))
        {
            return Result<ProductoEdicion>.Fallo(Result.Validacion(
                nameof(id),
                "El identificador debe tener 24 caracteres hexadecimales en minúscula."));
        }

        var producto =
            await _productos.ObtenerPorIdAsync(
                id,
                true);

        if (producto is null)
        {
            return Result<ProductoEdicion>.Fallo(
                Result.NoEncontrado(
                    "El producto no existe o está inactivo."));
        }

        var categorias =
            await _catalogos.ObtenerCategoriasActivasAsync();

        var marcas =
            await _catalogos.ObtenerMarcasActivasAsync();

        var input = new ProductoInput
        {
            Nombre = producto.Nombre,
            DescripcionEspecifica =
                producto.DescripcionEspecifica,
            EsPerecedero = producto.EsPerecedero,
            FechaVencimiento = producto.FechaVencimiento,
            Stock = producto.Stock,
            PrecioVenta = producto.PrecioVenta,
            CostoAdquisicion =
                producto.CostoAdquisicionActual,
            CategoriaId =
                producto.Categoria.Id,
            MarcaId =
                producto.Marca.Id
        };

        return Result<ProductoEdicion>.Exito(
            new ProductoEdicion(
                input,
                categorias
                    .Select(item =>
                        new CategoriaProductoOption(
                            item.Id,
                            item.Nombre))
                    .ToList(),
                marcas
                    .Select(item =>
                        new MarcaProductoOption(
                            item.Id,
                            item.Nombre))
                    .ToList()));
    }
}