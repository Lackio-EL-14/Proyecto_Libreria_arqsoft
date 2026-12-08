using Libreria.Servicio.Productos.Application.Abstractions;
using Libreria.Servicio.Productos.Domain;
using Libreria.Servicio.Productos.Application.Models.Productos;

namespace Libreria.Servicio.Productos.Application.UseCases.Productos;

public sealed class ObtenerDetalleProductoUseCase
{
    private readonly IProductoRepository _repository;

    public ObtenerDetalleProductoUseCase(IProductoRepository repository)
    {
        _repository = repository;
    }

    public async Task<Result<ProductoDetalle>> EjecutarAsync(string id)
    {
        if (!IdentificadorMongo.EsValido(id))
        {
            return Result<ProductoDetalle>.Fallo(Result.Validacion(
                nameof(id),
                "El identificador debe tener 24 caracteres hexadecimales en minúscula."));
        }

        var producto = await _repository.ObtenerPorIdAsync(
            id,
            true);

        if (producto is null)
        {
            return Result<ProductoDetalle>.Fallo(
                Result.NoEncontrado("El producto no existe."));
        }

        return Result<ProductoDetalle>.Exito(
            new ProductoDetalle(
                producto.Id,
                producto.Nombre,
                producto.DescripcionEspecifica,
                producto.EsPerecedero,
                producto.FechaVencimiento,
                producto.Stock,
                producto.PrecioVenta,
                producto.CostoAdquisicionActual,
                producto.Categoria.Id,
                producto.Categoria.Nombre,
                producto.Marca.Id,
                producto.Marca.Nombre,
                producto.UsuarioCreacionId,
                producto.FechaCreacion,
                producto.UsuarioModificacionId,
                producto.FechaModificacion));
    }
}