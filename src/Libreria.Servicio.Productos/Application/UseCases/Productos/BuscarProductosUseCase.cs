using Libreria.Servicio.Productos.Application.Abstractions;
using Libreria.Servicio.Productos.Application.Models.Productos;
using Libreria.Servicio.Productos.Domain;

namespace Libreria.Servicio.Productos.Application.UseCases.Productos;

public sealed class BuscarProductosUseCase
{
    private readonly IProductoRepository _repository;

    public BuscarProductosUseCase(
        IProductoRepository repository)
    {
        _repository = repository;
    }

    public async Task<IReadOnlyList<ProductoBusquedaItem>> EjecutarAsync(
        string? termino)
    {
        var terminoNormalizado = Texto.Normalizar(termino);

        var productos = await _repository.BuscarDisponiblesAsync(
            terminoNormalizado);

        return productos
            .Select(producto => new ProductoBusquedaItem(
                producto.Id,
                producto.Nombre,
                producto.DescripcionEspecifica,
                producto.PrecioVenta,
                producto.Stock))
            .ToList();
    }
}
