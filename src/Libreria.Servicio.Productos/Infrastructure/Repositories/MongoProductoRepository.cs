using System.Text.RegularExpressions;
using Libreria.Servicio.Productos.Application.Abstractions;
using Libreria.Servicio.Productos.Application.Models.Productos;
using Libreria.Servicio.Productos.Domain.Entities;
using Libreria.Servicio.Productos.Infrastructure.Mongo;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Libreria.Servicio.Productos.Infrastructure.Repositories;

public sealed class MongoProductoRepository : IProductoRepository
{
    private readonly MongoContext _context;
    private readonly IUsuarioActual _usuarioActual;

    public MongoProductoRepository(
        MongoContext context,
        IUsuarioActual usuarioActual)
    {
        _context = context;
        _usuarioActual = usuarioActual;
    }

    public async Task<IReadOnlyList<Producto>> BuscarDisponiblesAsync(
        string termino)
    {
        var filtros = Builders<Producto>.Filter;

        var filtro =
            filtros.Eq(producto => producto.Estado, true)
            & filtros.Gt(producto => producto.Stock, 0);

        if (!string.IsNullOrWhiteSpace(termino))
        {
            var regex = new BsonRegularExpression(
                Regex.Escape(termino),
                "i");

            filtro &= filtros.Regex(
                producto => producto.Nombre,
                regex);
        }

        return await _context.Productos
            .Find(filtro)
            .SortBy(producto => producto.Nombre)
            .ToListAsync();
    }

    public async Task<IReadOnlyList<Producto>> ObtenerPorIdsAsync(
        IReadOnlyCollection<string> ids)
    {
        var filtro = Builders<Producto>.Filter.In(
            producto => producto.Id,
            ids);

        return await _context.Productos
            .Find(filtro)
            .ToListAsync();
    }

    public async Task<IReadOnlyList<Producto>> ObtenerActivasAsync(
        string? busqueda = null)
    {
        var filtro = Builders<Producto>.Filter.Eq(
            producto => producto.Estado,
            true);

        if (!string.IsNullOrWhiteSpace(busqueda))
        {
            var regex = new BsonRegularExpression(
                Regex.Escape(busqueda.Trim()),
                "i");

            filtro &= Builders<Producto>.Filter.Regex(
                    producto => producto.Nombre,
                    regex)
                | Builders<Producto>.Filter.Regex(
                    producto => producto.DescripcionEspecifica,
                    regex);
        }

        return await _context.Productos
            .Find(filtro)
            .SortBy(producto => producto.Nombre)
            .ToListAsync();
    }

    /// <summary>Ordena en MongoDB por la columna pedida; a igual valor, por nombre.</summary>
    private static SortDefinition<Producto> CrearOrden(OrdenProductos orden, bool descendente)
    {
        System.Linq.Expressions.Expression<Func<Producto, object>> campo = orden switch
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

        var porColumna = descendente
            ? Builders<Producto>.Sort.Descending(campo)
            : Builders<Producto>.Sort.Ascending(campo);
        return porColumna.Ascending(producto => producto.Nombre);
    }

    public async Task<Producto?> ObtenerPorIdAsync(
        string id,
        bool estadoEsperado)
    {
        var filtro =
            Builders<Producto>.Filter.Eq(
                producto => producto.Id,
                id)
            & Builders<Producto>.Filter.Eq(
                producto => producto.Estado,
                estadoEsperado);

        return await _context.Productos
            .Find(filtro)
            .FirstOrDefaultAsync();
    }

    public async Task CrearAsync(Producto entidad)
    {
        var usuarioId = ObtenerUsuarioId();

        entidad.Id =
            string.IsNullOrEmpty(entidad.Id)
                ? ObjectId.GenerateNewId().ToString()
                : entidad.Id;

        entidad.Estado = true;
        entidad.FechaCreacion = DateTime.UtcNow;
        entidad.FechaModificacion = null;
        entidad.UsuarioCreacionId = usuarioId;
        entidad.UsuarioModificacionId = null;

        entidad.HistoricoCostos =
        [
            new HistoricoCosto
            {
                CostoAdquisicion = entidad.CostoAdquisicionActual,
                FechaVencimiento = entidad.FechaVencimiento,
                TipoCambioUsd = null,
                Motivo = "Registro inicial",
                FechaVigencia = entidad.FechaCreacion,
                UsuarioCreacionId = usuarioId
            }
        ];

        await _context.Productos.InsertOneAsync(entidad);
    }

    public async Task<bool> ActualizarAsync(Producto entidad)
    {
        var actual = await ObtenerPorIdAsync(
            entidad.Id,
            true);

        if (actual is null)
            return false;

        var usuarioId = ObtenerUsuarioId();
        var fechaModificacion = DateTime.UtcNow;

        var filtro =
            Builders<Producto>.Filter.Eq(
                producto => producto.Id,
                entidad.Id)
            & Builders<Producto>.Filter.Eq(
                producto => producto.Estado,
                true);

        var actualizaciones = new List<UpdateDefinition<Producto>>
        {
            Builders<Producto>.Update.Set(
                producto => producto.Nombre,
                entidad.Nombre),

            Builders<Producto>.Update.Set(
                producto => producto.DescripcionEspecifica,
                entidad.DescripcionEspecifica),

            Builders<Producto>.Update.Set(
                producto => producto.EsPerecedero,
                entidad.EsPerecedero),

            Builders<Producto>.Update.Set(
                producto => producto.FechaVencimiento,
                entidad.FechaVencimiento),

            Builders<Producto>.Update.Set(
                producto => producto.Stock,
                entidad.Stock),

            Builders<Producto>.Update.Set(
                producto => producto.PrecioVenta,
                entidad.PrecioVenta),

            Builders<Producto>.Update.Set(
                producto => producto.CostoAdquisicionActual,
                entidad.CostoAdquisicionActual),

            Builders<Producto>.Update.Set(
                producto => producto.Categoria,
                entidad.Categoria),

            Builders<Producto>.Update.Set(
                producto => producto.Marca,
                entidad.Marca),

            Builders<Producto>.Update.Set(
                producto => producto.FechaModificacion,
                fechaModificacion),

            Builders<Producto>.Update.Set(
                producto => producto.UsuarioModificacionId,
                usuarioId)
        };

        if (actual.CostoAdquisicionActual != entidad.CostoAdquisicionActual)
        {
            actualizaciones.Add(
                Builders<Producto>.Update.Push(
                    producto => producto.HistoricoCostos,
                    new HistoricoCosto
                    {
                        CostoAdquisicion = entidad.CostoAdquisicionActual,
                        FechaVencimiento = entidad.FechaVencimiento,
                        TipoCambioUsd = null,
                        Motivo = "Edición manual",
                        FechaVigencia = fechaModificacion,
                        UsuarioCreacionId = usuarioId
                    }));
        }

        var actualizacion =
            Builders<Producto>.Update.Combine(actualizaciones);

        var resultado = await _context.Productos.UpdateOneAsync(
            filtro,
            actualizacion);

        return resultado.ModifiedCount == 1;
    }

    public async Task<bool> CambiarEstadoAsync(
        string id,
        bool nuevoEstado)
    {
        var usuarioId = ObtenerUsuarioId();

        var filtro =
            Builders<Producto>.Filter.Eq(
                producto => producto.Id,
                id)
            & Builders<Producto>.Filter.Eq(
                producto => producto.Estado,
                !nuevoEstado);

        var actualizacion = Builders<Producto>.Update
            .Set(producto => producto.Estado, nuevoEstado)
            .Set(producto => producto.FechaModificacion, DateTime.UtcNow)
            .Set(
                producto => producto.UsuarioModificacionId,
                usuarioId);

        var resultado = await _context.Productos.UpdateOneAsync(
            filtro,
            actualizacion);

        return resultado.ModifiedCount == 1;
    }

    public async Task<bool> ExisteValorAsync(
        string campo,
        string valor,
        string? excluirId = null)
    {
        if (campo != "Nombre")
        {
            throw new ArgumentException(
                $"El campo '{campo}' no puede utilizarse para comprobar duplicados.",
                nameof(campo));
        }

        var filtro = Builders<Producto>.Filter.Eq(
            producto => producto.Nombre,
            valor);

        if (excluirId is not null)
        {
            filtro &= Builders<Producto>.Filter.Ne(
                producto => producto.Id,
                excluirId);
        }

        return await _context.Productos.CountDocumentsAsync(filtro) > 0;
    }

    public Task<bool> TieneRelacionesAsync(string id)
    {
        // El histórico está embebido dentro del mismo producto,
        // por lo que no constituye una relación externa que impida
        // realizar la baja lógica.
        return Task.FromResult(false);
    }

    public async Task ActualizarCategoriaEmbebidaAsync(
        string categoriaId,
        string nuevoNombre)
    {
        var filtro = Builders<Producto>.Filter.Eq(
            producto => producto.Categoria.Id,
            categoriaId.ToLowerInvariant());

        var usuarioId = ObtenerUsuarioId();

        var actualizacion = Builders<Producto>.Update
            .Set(producto => producto.Categoria.Nombre, nuevoNombre)
            .Set(producto => producto.FechaModificacion, DateTime.UtcNow)
            .Set(producto => producto.UsuarioModificacionId, usuarioId);

        await _context.Productos.UpdateManyAsync(
            filtro,
            actualizacion);
    }

    public async Task ActualizarMarcaEmbebidaAsync(
        string marcaId,
        string nuevoNombre)
    {
        var filtro = Builders<Producto>.Filter.Eq(
            producto => producto.Marca.Id,
            marcaId.ToLowerInvariant());

        var usuarioId = ObtenerUsuarioId();

        var actualizacion = Builders<Producto>.Update
            .Set(producto => producto.Marca.Nombre, nuevoNombre)
            .Set(producto => producto.FechaModificacion, DateTime.UtcNow)
            .Set(producto => producto.UsuarioModificacionId, usuarioId);

        await _context.Productos.UpdateManyAsync(
            filtro,
            actualizacion);
    }

    private int ObtenerUsuarioId() =>
        _usuarioActual.ExigirUsuarioId();

    public async Task<IReadOnlyList<Producto>> ObtenerFiltradasAsync(
        string? busqueda,
        string? categoriaId,
        string? marcaId,
        bool? estado,
        OrdenProductos orden = OrdenProductos.Nombre,
        bool descendente = false)
    {
        var filtro = Builders<Producto>.Filter.Empty;

        if (estado.HasValue)
        {
            filtro &= Builders<Producto>.Filter.Eq(
                producto => producto.Estado,
                estado.Value);
        }

        if (!string.IsNullOrWhiteSpace(busqueda))
        {
            var termino = Regex.Escape(busqueda.Trim());
            var regex = new BsonRegularExpression(termino, "i");

            var filtroBusqueda =
                Builders<Producto>.Filter.Regex(
                    producto => producto.Nombre,
                    regex)
                | Builders<Producto>.Filter.Regex(
                    producto => producto.DescripcionEspecifica,
                    regex);

            filtro &= filtroBusqueda;
        }

        if (categoriaId is not null)
        {
            filtro &= Builders<Producto>.Filter.Eq(
                producto => producto.Categoria.Id,
                categoriaId.ToLowerInvariant());
        }

        if (marcaId is not null)
        {
            filtro &= Builders<Producto>.Filter.Eq(
                producto => producto.Marca.Id,
                marcaId.ToLowerInvariant());
        }

        return await _context.Productos
            .Find(filtro)
            .Sort(CrearOrden(orden, descendente))
            .ToListAsync();
    }
}
