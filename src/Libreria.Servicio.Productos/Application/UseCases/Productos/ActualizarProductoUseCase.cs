using Libreria.Servicio.Productos.Application.Abstractions;
using Libreria.Servicio.Productos.Domain;
using Libreria.Servicio.Productos.Application.Models.Productos;
using Libreria.Servicio.Productos.Application.Validators;
using Libreria.Servicio.Productos.Domain.Entities;

namespace Libreria.Servicio.Productos.Application.UseCases.Productos;

public sealed class ActualizarProductoUseCase
{
    private readonly IUsuarioActual _usuarioActual;
    private readonly IProductoRepository _productos;
    private readonly ICatalogoProductoRepository _catalogos;
    private readonly ProductoValidator _validator;

    public ActualizarProductoUseCase(
        IProductoRepository productos,
        ICatalogoProductoRepository catalogos,
        ProductoValidator validator,
        IUsuarioActual usuarioActual)
    {
        _usuarioActual = usuarioActual;
        _productos = productos;
        _catalogos = catalogos;
        _validator = validator;
    }

    public async Task<Result> EjecutarAsync(
        string id,
        ProductoInput input)
    {
        if (!IdentificadorMongo.EsValido(id))
        {
            return Result.Validacion(
                nameof(id),
                "El identificador debe tener 24 caracteres hexadecimales en minúscula.");
        }

        if (_usuarioActual.UsuarioId is not int usuarioId || usuarioId <= 0)
        {
            return Result.Validacion(
                nameof(IUsuarioActual.UsuarioId),
                "No se pudo identificar al usuario que realiza la operación.");
        }

        var actual =
            await _productos.ObtenerPorIdAsync(
                id,
                true);

        if (actual is null)
        {
            return Result.NoEncontrado(
                "El producto no existe o está inactivo.");
        }

        var validacion =
            await _validator.ValidarAsync(
                input,
                id);

        if (!validacion.EsExito)
            return validacion;

        var categoria =
            await _catalogos.ObtenerCategoriaActivaAsync(
                input.CategoriaId);

        var marca =
            await _catalogos.ObtenerMarcaActivaAsync(
                input.MarcaId);

        if (categoria is null)
        {
            return Result.Validacion(
                "CategoriaId",
                "La categoría seleccionada no existe o está inactiva.");
        }

        if (marca is null)
        {
            return Result.Validacion(
                "MarcaId",
                "La marca seleccionada no existe o está inactiva.");
        }

        actual.Nombre = input.Nombre;
        actual.DescripcionEspecifica =
            input.DescripcionEspecifica;
        actual.EsPerecedero = input.EsPerecedero;
        actual.FechaVencimiento =
            input.FechaVencimiento;
        actual.Stock = input.Stock;
        actual.PrecioVenta = input.PrecioVenta;

        // Si cambia, MongoProductoRepository hará:
        // $set del costo + $push del histórico
        // en una única actualización.
        actual.CostoAdquisicionActual =
            input.CostoAdquisicion;

        actual.Categoria = new ReferenciaCatalogo
        {
            Id = categoria.Id,
            Nombre = categoria.Nombre
        };

        actual.Marca = new ReferenciaCatalogo
        {
            Id = marca.Id,
            Nombre = marca.Nombre
        };

        var actualizado =
            await _productos.ActualizarAsync(actual);

        return actualizado
            ? Result.Exito()
            : Result.Conflicto(
                string.Empty,
                "No fue posible actualizar el producto.");
    }
}