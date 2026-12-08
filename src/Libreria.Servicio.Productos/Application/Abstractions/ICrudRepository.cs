using Libreria.Servicio.Productos.Domain.Entities;

namespace Libreria.Servicio.Productos.Application.Abstractions;

public interface ICrudRepository<TEntity> where TEntity : class
{
    Task<IReadOnlyList<TEntity>> ObtenerActivasAsync(string? busqueda = null);

    Task<TEntity?> ObtenerPorIdAsync(
        string id,
        bool estadoEsperado);

    Task CrearAsync(TEntity entidad);

    Task<bool> ActualizarAsync(TEntity entidad);

    Task<bool> CambiarEstadoAsync(
        string id,
        bool nuevoEstado);

    Task<bool> ExisteValorAsync(
        string campo,
        string valor,
        string? excluirId = null);

    Task<bool> TieneRelacionesAsync(string id);
}