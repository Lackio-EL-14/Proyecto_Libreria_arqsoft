using Libreria.Servicio.Productos.Application.Abstractions;
using Libreria.Servicio.Productos.Domain;
using Libreria.Servicio.Productos.Application.Factories;
using Libreria.Servicio.Productos.Application.Models.Marcas;
using Libreria.Servicio.Productos.Application.Validators;
using Libreria.Servicio.Productos.Domain.Entities;

namespace Libreria.Servicio.Productos.Application.UseCases.Marcas;

public sealed class CrearMarcaUseCase
{
    private readonly IUsuarioActual _usuarioActual;
    private readonly CrudRepositoryFactory<Marca> _factory;
    private readonly MarcaValidator _validator;

    public CrearMarcaUseCase(
        CrudRepositoryFactory<Marca> factory,
        MarcaValidator validator,
        IUsuarioActual usuarioActual)
    {
        _usuarioActual = usuarioActual;
        _factory = factory;
        _validator = validator;
    }

    public async Task<Result<string>> EjecutarAsync(
        MarcaInput input)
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

        var marca = new Marca
        {
            Nombre = input.Nombre,
            Descripcion = input.Descripcion,
            PaisOrigen = input.PaisOrigen,
            SitioWeb = input.SitioWeb
        };

        var repository = _factory.CrearRepositorio();

        await repository.CrearAsync(marca);

        return Result<string>.Exito(marca.Id);
    }
}