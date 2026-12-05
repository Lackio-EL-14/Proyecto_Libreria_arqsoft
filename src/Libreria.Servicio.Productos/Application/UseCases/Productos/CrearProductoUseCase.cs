using Libreria.Servicio.Productos.Application.Abstractions;
using Libreria.Servicio.Productos.Domain;
using Libreria.Servicio.Productos.Application.Models.Productos;
using Libreria.Servicio.Productos.Application.Validators;
using Libreria.Servicio.Productos.Domain.Entities;

namespace Libreria.Servicio.Productos.Application.UseCases.Productos;

public sealed class CrearProductoUseCase
{
    private readonly IUsuarioActual _usuarioActual;
    private readonly IProductoRepository _productos;
    private readonly ICatalogoProductoRepository _catalogos;
    private readonly ProductoValidator _validator;

    public CrearProductoUseCase(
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

    public async Task<Result<string>> EjecutarAsync(
        ProductoInput input)
    {
        if (_usuarioActual.UsuarioId is not int usuarioId || usuarioId <= 0)
        {
            return Result<string>.Fallo(Result.Validacion(
                nameof(IUsuarioActual.UsuarioId),
                "No se pudo identificar al usuario que realiza la operación."));
        }

        var validacion =
            await _validator.ValidarAsync(input);

        if (!validacion.EsExito)
            return Result<string>.Fallo(validacion);

        var categoria =
            await _catalogos.ObtenerCategoriaActivaAsync(
                input.CategoriaId);

        var marca =
            await _catalogos.ObtenerMarcaActivaAsync(
                input.MarcaId);

        if (categoria is null)
        {
            return Result<string>.Fallo(
                Result.Validacion(
                    "CategoriaId",
                    "La categoría seleccionada no existe o está inactiva."));
        }

        if (marca is null)
        {
            return Result<string>.Fallo(
                Result.Validacion(
                    "MarcaId",
                    "La marca seleccionada no existe o está inactiva."));
        }

        var producto = new Producto
        {
            Nombre = input.Nombre,
            DescripcionEspecifica = input.DescripcionEspecifica,
            EsPerecedero = input.EsPerecedero,
            FechaVencimiento = input.FechaVencimiento,
            Stock = input.Stock,
            PrecioVenta = input.PrecioVenta,
            CostoAdquisicionActual = input.CostoAdquisicion,

            Categoria = new ReferenciaCatalogo
            {
                Id = categoria.Id,
                Nombre = categoria.Nombre
            },

            Marca = new ReferenciaCatalogo
            {
                Id = marca.Id,
                Nombre = marca.Nombre
            }
        };

        await _productos.CrearAsync(producto);

        return Result<string>.Exito(producto.Id);
    }
}