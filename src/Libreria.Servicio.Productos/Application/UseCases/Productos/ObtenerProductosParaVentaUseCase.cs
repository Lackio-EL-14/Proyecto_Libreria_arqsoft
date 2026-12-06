using Libreria.Servicio.Productos.Application.Abstractions;
using Libreria.Servicio.Productos.Application.Models.Productos;
using Libreria.Servicio.Productos.Domain;

namespace Libreria.Servicio.Productos.Application.UseCases.Productos;

public sealed class ObtenerProductosParaVentaUseCase
{
    private readonly IProductoRepository _repository;

    public ObtenerProductosParaVentaUseCase(
        IProductoRepository repository)
    {
        _repository = repository;
    }

    public async Task<Result<IReadOnlyList<ProductoParaVentaItem>>> EjecutarAsync(
        string? ids)
    {
        if (string.IsNullOrWhiteSpace(ids))
        {
            return Result<IReadOnlyList<ProductoParaVentaItem>>.Fallo(
                Result.Validacion(
                    nameof(ids),
                    "Debe proporcionar al menos un identificador de producto."));
        }

        var identificadores = ids.Split(
            ',',
            StringSplitOptions.TrimEntries);

        if (identificadores.Any(id => !IdentificadorMongo.EsValido(id)))
        {
            return Result<IReadOnlyList<ProductoParaVentaItem>>.Fallo(
                Result.Validacion(
                    nameof(ids),
                    "Cada identificador debe tener 24 caracteres hexadecimales en minúscula."));
        }

        var idsUnicos = identificadores
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        var productos = await _repository.ObtenerPorIdsAsync(idsUnicos);

        var items = productos
            .Select(producto => new ProductoParaVentaItem(
                producto.Id,
                producto.Nombre,
                producto.PrecioVenta,
                producto.CostoAdquisicionActual,
                producto.Stock,
                producto.Estado))
            .ToList();

        return Result<IReadOnlyList<ProductoParaVentaItem>>.Exito(items);
    }
}
