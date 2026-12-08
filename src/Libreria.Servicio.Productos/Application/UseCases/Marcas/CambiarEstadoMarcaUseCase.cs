using Libreria.Servicio.Productos.Application.Abstractions;
using Libreria.Servicio.Productos.Domain;
using Libreria.Servicio.Productos.Application.Factories;
using Libreria.Servicio.Productos.Domain.Entities;

namespace Libreria.Servicio.Productos.Application.UseCases.Marcas;

public sealed class CambiarEstadoMarcaUseCase
{
    private readonly IUsuarioActual _usuarioActual;
    private readonly CrudRepositoryFactory<Marca> _factory;

    public CambiarEstadoMarcaUseCase(
        CrudRepositoryFactory<Marca> factory,
        IUsuarioActual usuarioActual)
    {
        _usuarioActual = usuarioActual;
        _factory = factory;
    }

    public async Task<Result> EjecutarAsync(
        string id,
        bool nuevoEstado)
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
                !nuevoEstado);

        if (actual is null)
        {
            return Result.NoEncontrado(
                "La marca no existe o ya tiene ese estado.");
        }

        if (!nuevoEstado
            && await repository.TieneRelacionesAsync(id))
        {
            return Result.Conflicto(
                "Estado",
                "No se puede dar de baja una marca con productos activos.");
        }

        var cambiado =
            await repository.CambiarEstadoAsync(
                id,
                nuevoEstado);

        return cambiado
            ? Result.Exito()
            : Result.Conflicto(
                "Estado",
                "No fue posible cambiar el estado de la marca.");
    }
}