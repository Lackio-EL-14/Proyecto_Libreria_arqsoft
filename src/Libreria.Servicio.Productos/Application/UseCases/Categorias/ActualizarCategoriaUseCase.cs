using Libreria.Servicio.Productos.Application.Abstractions;
using Libreria.Servicio.Productos.Domain;
using Libreria.Servicio.Productos.Application.Factories;
using Libreria.Servicio.Productos.Application.Models.Categorias;
using Libreria.Servicio.Productos.Application.Validators;
using Libreria.Servicio.Productos.Domain.Entities;

namespace Libreria.Servicio.Productos.Application.UseCases.Categorias;

public sealed class ActualizarCategoriaUseCase
{
    private readonly IUsuarioActual _usuarioActual;
    private readonly CrudRepositoryFactory<Categoria> _factory;
    private readonly CategoriaValidator _validator;
    private readonly IProductoRepository _productos;

    public ActualizarCategoriaUseCase(
        CrudRepositoryFactory<Categoria> factory,
        CategoriaValidator validator,
        IProductoRepository productos,
        IUsuarioActual usuarioActual)
    {
        _usuarioActual = usuarioActual;
        _factory = factory;
        _validator = validator;
        _productos = productos;
    }

    public async Task<Result> EjecutarAsync(
        string id,
        CategoriaInput input)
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

        var repository = _factory.CrearRepositorio();

        var actual =
            await repository.ObtenerPorIdAsync(
                id,
                true);

        if (actual is null)
        {
            return Result.NoEncontrado(
                "La categoría no existe o está inactiva.");
        }

        var validacion =
            await _validator.ValidarAsync(
                input,
                id);

        if (!validacion.EsExito)
            return validacion;

        var cambioNombre = !string.Equals(
            actual.Nombre,
            input.Nombre,
            StringComparison.Ordinal);

        actual.Nombre = input.Nombre;
        actual.Descripcion = input.Descripcion;
        actual.Ubicacion = input.Ubicacion;

        var actualizada =
            await repository.ActualizarAsync(actual);

        if (!actualizada)
        {
            return Result.Conflicto(
                string.Empty,
                "No fue posible actualizar la categoría.");
        }

        if (cambioNombre)
        {
            await _productos.ActualizarCategoriaEmbebidaAsync(
                id,
                input.Nombre);
        }

        return Result.Exito();
    }
}