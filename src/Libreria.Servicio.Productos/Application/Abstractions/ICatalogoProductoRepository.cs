using Libreria.Servicio.Productos.Domain.Entities;

namespace Libreria.Servicio.Productos.Application.Abstractions;

public interface ICatalogoProductoRepository
{
    Task<IReadOnlyList<Categoria>> ObtenerCategoriasActivasAsync();

    Task<IReadOnlyList<Marca>> ObtenerMarcasActivasAsync();
    Task<Categoria?> ObtenerCategoriaActivaAsync(string id);

    Task<Marca?> ObtenerMarcaActivaAsync(string id);

    Task<bool> ExisteCategoriaActivaAsync(string id);

    Task<bool> ExisteMarcaActivaAsync(string id);


}