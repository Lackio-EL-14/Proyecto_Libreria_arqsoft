using Libreria.Servicio.Productos.Application.Abstractions;
using Libreria.Servicio.Productos.Application.Models.Productos;
using Libreria.Servicio.Productos.Domain.Entities;

namespace Libreria.Servicio.Productos.Tests.Fakes;

public sealed class ProductoRepositoryFalso : IProductoRepository
{
    private readonly List<Producto> _productos = [];

    public void Agregar(Producto producto)
    {
        _productos.Add(producto);
    }

    public Task<IReadOnlyList<Producto>> BuscarDisponiblesAsync(
        string termino)
    {
        IEnumerable<Producto> consulta = _productos.Where(
            producto => producto.Estado && producto.Stock > 0);

        if (!string.IsNullOrWhiteSpace(termino))
        {
            consulta = consulta.Where(producto =>
                producto.Nombre.Contains(
                    termino,
                    StringComparison.OrdinalIgnoreCase));
        }

        return Task.FromResult<IReadOnlyList<Producto>>(
            consulta
                .OrderBy(producto => producto.Nombre, StringComparer.Ordinal)
                .ToList());
    }

    public Task<IReadOnlyList<Producto>> ObtenerPorIdsAsync(
        IReadOnlyCollection<string> ids)
    {
        var identificadores = ids.ToHashSet(StringComparer.Ordinal);

        return Task.FromResult<IReadOnlyList<Producto>>(
            _productos
                .Where(producto => identificadores.Contains(producto.Id))
                .ToList());
    }

    public Task<IReadOnlyList<Producto>> ObtenerActivasAsync(
        string? busqueda = null)
    {
        IEnumerable<Producto> consulta =
            _productos.Where(producto => producto.Estado);

        if (!string.IsNullOrWhiteSpace(busqueda))
        {
            consulta = consulta.Where(producto =>
                producto.Nombre.Contains(
                    busqueda,
                    StringComparison.OrdinalIgnoreCase)
                || (producto.DescripcionEspecifica?.Contains(
                    busqueda,
                    StringComparison.OrdinalIgnoreCase) ?? false));
        }

        return Task.FromResult<IReadOnlyList<Producto>>(
            consulta.ToList());
    }

    public Task<Producto?> ObtenerPorIdAsync(
        string id,
        bool estadoEsperado)
    {
        return Task.FromResult(
            _productos.FirstOrDefault(producto =>
                producto.Id == id
                && producto.Estado == estadoEsperado));
    }

    public Task CrearAsync(Producto entidad)
    {
        if (string.IsNullOrEmpty(entidad.Id))
            entidad.Id = MongoDB.Bson.ObjectId.GenerateNewId().ToString();

        entidad.Estado = true;

        if (entidad.FechaCreacion == default)
            entidad.FechaCreacion = DateTime.UtcNow;

        _productos.Add(entidad);

        return Task.CompletedTask;
    }

    public Task<bool> ActualizarAsync(Producto entidad)
    {
        return Task.FromResult(true);
    }

    public Task<bool> CambiarEstadoAsync(
        string id,
        bool nuevoEstado)
    {
        var producto = _productos.FirstOrDefault(
            item => item.Id == id);

        if (producto is null)
            return Task.FromResult(false);

        producto.Estado = nuevoEstado;
        return Task.FromResult(true);
    }

    public Task<bool> ExisteValorAsync(
        string campo,
        string valor,
        string? excluirId = null)
    {
        if (!string.Equals(
                campo,
                "Nombre",
                StringComparison.OrdinalIgnoreCase))
        {
            return Task.FromResult(false);
        }

        var existe = _productos.Any(producto =>
            (excluirId is null
                || producto.Id != excluirId)
            && string.Equals(
                producto.Nombre,
                valor,
                StringComparison.OrdinalIgnoreCase));

        return Task.FromResult(existe);
    }

    public Task<bool> TieneRelacionesAsync(string id)
    {
        return Task.FromResult(false);
    }

    public Task ActualizarCategoriaEmbebidaAsync(
        string categoriaId,
        string nuevoNombre)
    {
        foreach (var producto in _productos.Where(producto =>
                    producto.Categoria.Id
                        == categoriaId))
        {
            producto.Categoria.Nombre = nuevoNombre;
        }

        return Task.CompletedTask;
    }

    public Task ActualizarMarcaEmbebidaAsync(
        string marcaId,
        string nuevoNombre)
    {
        foreach (var producto in _productos.Where(producto =>
                    producto.Marca.Id
                        == marcaId))
        {
            producto.Marca.Nombre = nuevoNombre;
        }

        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<Producto>> ObtenerFiltradasAsync(
        string? busqueda,
        string? categoriaId,
        string? marcaId,
        bool? estado,
        OrdenProductos orden = OrdenProductos.Nombre,
        bool descendente = false)
    {
        IEnumerable<Producto> consulta = _productos;

        if (estado.HasValue)
        {
            consulta = consulta.Where(producto =>
                producto.Estado == estado.Value);
        }

        if (!string.IsNullOrWhiteSpace(busqueda))
        {
            var termino = busqueda.Trim();

            consulta = consulta.Where(producto =>
                producto.Nombre.Contains(
                    termino,
                    StringComparison.OrdinalIgnoreCase)
                || (producto.DescripcionEspecifica?.Contains(
                        termino,
                        StringComparison.OrdinalIgnoreCase)
                    ?? false));
        }

        if (categoriaId is not null)
        {
            consulta = consulta.Where(producto =>
                producto.Categoria.Id
                    == categoriaId);
        }

        if (marcaId is not null)
        {
            consulta = consulta.Where(producto =>
                producto.Marca.Id
                    == marcaId);
        }

        Func<Producto, object> campo = orden switch
        {
            OrdenProductos.Categoria => producto => producto.Categoria.Nombre,
            OrdenProductos.Marca => producto => producto.Marca.Nombre,
            OrdenProductos.Perecedero => producto => producto.EsPerecedero,
            OrdenProductos.Estado => producto => producto.Estado,
            OrdenProductos.Stock => producto => producto.Stock,
            OrdenProductos.Precio => producto => producto.PrecioVenta,
            OrdenProductos.Costo => producto => producto.CostoAdquisicionActual,
            _ => producto => producto.Nombre
        };

        IReadOnlyList<Producto> resultado =
            (descendente ? consulta.OrderByDescending(campo) : consulta.OrderBy(campo))
                .ThenBy(producto => producto.Nombre)
                .ToList();

        return Task.FromResult(resultado);
    }
}
