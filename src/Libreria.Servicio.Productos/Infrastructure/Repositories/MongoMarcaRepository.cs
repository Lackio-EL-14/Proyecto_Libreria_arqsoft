using System.Text.RegularExpressions;
using Libreria.Servicio.Productos.Application.Abstractions;
using Libreria.Servicio.Productos.Domain.Entities;
using Libreria.Servicio.Productos.Infrastructure.Mongo;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Libreria.Servicio.Productos.Infrastructure.Repositories;

public sealed class MongoMarcaRepository : ICrudRepository<Marca>
{
    private readonly MongoContext _context;
    private readonly IUsuarioActual _usuarioActual;

    public MongoMarcaRepository(
        MongoContext context,
        IUsuarioActual usuarioActual)
    {
        _context = context;
        _usuarioActual = usuarioActual;
    }

    public async Task<IReadOnlyList<Marca>> ObtenerActivasAsync(
        string? busqueda = null)
    {
        var filtro = Builders<Marca>.Filter.Eq(
            marca => marca.Estado,
            true);

        if (!string.IsNullOrWhiteSpace(busqueda))
        {
            var regex = new BsonRegularExpression(
                Regex.Escape(busqueda.Trim()),
                "i");

            var filtroBusqueda =
                Builders<Marca>.Filter.Regex(
                    marca => marca.Nombre,
                    regex)
                | Builders<Marca>.Filter.Regex(
                    marca => marca.PaisOrigen,
                    regex);

            filtro &= filtroBusqueda;
        }

        return await _context.Marcas
            .Find(filtro)
            .SortBy(marca => marca.Nombre)
            .ToListAsync();
    }

    public async Task<Marca?> ObtenerPorIdAsync(
        string id,
        bool estadoEsperado)
    {
        var filtro =
            Builders<Marca>.Filter.Eq(
                marca => marca.Id,
                id)
            & Builders<Marca>.Filter.Eq(
                marca => marca.Estado,
                estadoEsperado);

        return await _context.Marcas
            .Find(filtro)
            .FirstOrDefaultAsync();
    }

    public async Task CrearAsync(Marca entidad)
    {
        var usuarioId = _usuarioActual.ExigirUsuarioId();

        entidad.Id =
            string.IsNullOrEmpty(entidad.Id)
                ? ObjectId.GenerateNewId().ToString()
                : entidad.Id;

        entidad.Estado = true;
        entidad.FechaCreacion = DateTime.UtcNow;
        entidad.FechaModificacion = null;
        entidad.UsuarioCreacionId = usuarioId;
        entidad.UsuarioModificacionId = null;

        await _context.Marcas.InsertOneAsync(entidad);
    }

    public async Task<bool> ActualizarAsync(Marca entidad)
    {
        var usuarioId = _usuarioActual.ExigirUsuarioId();

        var filtro =
            Builders<Marca>.Filter.Eq(
                marca => marca.Id,
                entidad.Id)
            & Builders<Marca>.Filter.Eq(
                marca => marca.Estado,
                true);

        var actualizacion = Builders<Marca>.Update
            .Set(marca => marca.Nombre, entidad.Nombre)
            .Set(marca => marca.Descripcion, entidad.Descripcion)
            .Set(marca => marca.PaisOrigen, entidad.PaisOrigen)
            .Set(marca => marca.SitioWeb, entidad.SitioWeb)
            .Set(marca => marca.FechaModificacion, DateTime.UtcNow)
            .Set(
                marca => marca.UsuarioModificacionId,
                usuarioId);

        var resultado = await _context.Marcas.UpdateOneAsync(
            filtro,
            actualizacion);

        return resultado.ModifiedCount == 1;
    }

    public async Task<bool> CambiarEstadoAsync(
        string id,
        bool nuevoEstado)
    {
        var usuarioId = _usuarioActual.ExigirUsuarioId();

        var filtro =
            Builders<Marca>.Filter.Eq(
                marca => marca.Id,
                id)
            & Builders<Marca>.Filter.Eq(
                marca => marca.Estado,
                !nuevoEstado);

        var actualizacion = Builders<Marca>.Update
            .Set(marca => marca.Estado, nuevoEstado)
            .Set(marca => marca.FechaModificacion, DateTime.UtcNow)
            .Set(
                marca => marca.UsuarioModificacionId,
                usuarioId);

        var resultado = await _context.Marcas.UpdateOneAsync(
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

        var filtro = Builders<Marca>.Filter.Eq(
            marca => marca.Nombre,
            valor);

        if (excluirId is not null)
        {
            filtro &= Builders<Marca>.Filter.Ne(
                marca => marca.Id,
                excluirId);
        }

        return await _context.Marcas.CountDocumentsAsync(filtro) > 0;
    }

    public async Task<bool> TieneRelacionesAsync(string id)
    {
        var filtro =
            Builders<Producto>.Filter.Eq(
                producto => producto.Marca.Id,
                id.ToLowerInvariant())
            & Builders<Producto>.Filter.Eq(
                producto => producto.Estado,
                true);

        return await _context.Productos.CountDocumentsAsync(filtro) > 0;
    }
}