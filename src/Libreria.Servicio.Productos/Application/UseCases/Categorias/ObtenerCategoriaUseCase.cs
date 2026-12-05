using Libreria.Servicio.Productos.Domain;
using Libreria.Servicio.Productos.Application.Factories;
using Libreria.Servicio.Productos.Application.Models.Categorias;
using Libreria.Servicio.Productos.Domain.Entities;

namespace Libreria.Servicio.Productos.Application.UseCases.Categorias;

public sealed class ObtenerCategoriaUseCase
{
    private readonly CrudRepositoryFactory<Categoria> _factory;

    public ObtenerCategoriaUseCase(
        CrudRepositoryFactory<Categoria> factory)
    {
        _factory = factory;
    }

    public async Task<Result<CategoriaItem>> EjecutarAsync(
        string id,
        bool estadoEsperado)
    {
        if (!IdentificadorMongo.EsValido(id))
        {
            return Result<CategoriaItem>.Fallo(Result.Validacion(
                nameof(id),
                "El identificador debe tener 24 caracteres hexadecimales en minúscula."));
        }

        var repository = _factory.CrearRepositorio();

        var categoria =
            await repository.ObtenerPorIdAsync(
                id,
                estadoEsperado);

        if (categoria is null)
        {
            return Result<CategoriaItem>.Fallo(
                Result.NoEncontrado(
                    "La categoría no existe."));
        }

        var tieneProductos =
            await repository.TieneRelacionesAsync(id);

        return Result<CategoriaItem>.Exito(
            new CategoriaItem(
                categoria.Id,
                categoria.Codigo,
                categoria.Nombre,
                categoria.Descripcion,
                categoria.Ubicacion,
                categoria.Estado,
                categoria.UsuarioCreacionId,
                categoria.FechaCreacion,
                categoria.UsuarioModificacionId,
                categoria.FechaModificacion,
                tieneProductos));
    }
}