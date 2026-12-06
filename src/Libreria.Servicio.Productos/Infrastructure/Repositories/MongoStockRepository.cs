using Libreria.Servicio.Productos.Application.Abstractions;
using Libreria.Servicio.Productos.Domain;
using Libreria.Servicio.Productos.Domain.Entities;
using Libreria.Servicio.Productos.Infrastructure.Mongo;
using Libreria.Servicio.Productos.Infrastructure.Transacciones;
using MongoDB.Driver;

namespace Libreria.Servicio.Productos.Infrastructure.Repositories;

/// <summary>
/// Adaptador MongoDB para las operaciones transaccionales
/// de stock de la saga.
/// </summary>
public sealed class MongoStockRepository(
    MongoContext context,
    SesionMongo sesion) : IStockRepository
{
    public async Task<IReadOnlyList<Producto>> ObtenerPorIdsAsync(
        IReadOnlyCollection<string> ids,
        CancellationToken cancellationToken = default)
    {
        var filtro = Builders<Producto>.Filter.In(
            producto => producto.Id, ids);

        return await context.Productos
            .Find(sesion.Sesion, filtro)
            .ToListAsync(cancellationToken);
    }

    public async Task<bool> AplicarCambioAsync(
        string productoId,
        int cantidad,
        TipoMovimientoStock tipo,
        int usuarioId,
        DateTime fecha,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(cantidad);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(usuarioId);

        var filtros = Builders<Producto>.Filter;

        var filtro = filtros.Eq(
            producto => producto.Id, productoId);

        int variacion;

        switch (tipo)
        {
            case TipoMovimientoStock.Venta:

                filtro &= filtros.Eq(
                    producto => producto.Estado, true);

                filtro &= filtros.Gte(
                    producto => producto.Stock, cantidad);

                variacion = -cantidad;
                break;

            case TipoMovimientoStock.Anulacion:

                filtro &= filtros.Gte(
                    producto => producto.Stock, 0);

                filtro &= filtros.Lte(
                    producto => producto.Stock,
                    int.MaxValue - cantidad);

                variacion = cantidad;
                break;

            default:
                throw new ArgumentOutOfRangeException(nameof(tipo));
        }

        var cambio = Builders<Producto>.Update
            .Inc(producto => producto.Stock, variacion)
            .Set(producto => producto.UsuarioModificacionId,
                (int?)usuarioId)
            .Set(producto => producto.FechaModificacion,
                (DateTime?)fecha);

        var resultado = await context.Productos.UpdateOneAsync(
            sesion.Sesion,
            filtro,
            cambio,
            cancellationToken: cancellationToken);

        return resultado.MatchedCount == 1;
    }
}
