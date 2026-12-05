using Libreria.Servicio.Productos.Application.Abstractions;
using Libreria.Servicio.Productos.Domain;
using Libreria.Servicio.Productos.Application.Factories;
using Libreria.Servicio.Productos.Application.Models.Categorias;
using Libreria.Servicio.Productos.Application.Validators;
using Libreria.Servicio.Productos.Domain.Entities;

namespace Libreria.Servicio.Productos.Application.UseCases.Categorias;

public sealed class CrearCategoriaUseCase
{
    private readonly IUsuarioActual _usuarioActual;
    private readonly CrudRepositoryFactory<Categoria> _factory;
    private readonly CategoriaValidator _validator;

    public CrearCategoriaUseCase(
        CrudRepositoryFactory<Categoria> factory,
        CategoriaValidator validator,
        IUsuarioActual usuarioActual)
    {
        _usuarioActual = usuarioActual;
        _factory = factory;
        _validator = validator;
    }

    public async Task<Result<string>> EjecutarAsync(
        CategoriaInput input)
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
        {
            return Result<string>.Fallo(validacion);
        }

        var categoria = new Categoria
        {
            Nombre = input.Nombre,
            Descripcion = input.Descripcion,
            Ubicacion = input.Ubicacion
        };

        var repository = _factory.CrearRepositorio();

        await repository.CrearAsync(categoria);

        return Result<string>.Exito(categoria.Id);
    }
}