using Libreria.Servicio.Productos.Application.Abstractions;
using Libreria.Servicio.Productos.Domain.Entities;
using Libreria.Servicio.Productos.Infrastructure.Mongo;
using Libreria.Servicio.Productos.Infrastructure.Transacciones;

namespace Libreria.Servicio.Productos.Infrastructure.Repositories;

/// <summary>
/// Persiste la bitácora de stock dentro de la misma
/// transacción que modifica los productos.
/// </summary>
public sealed class MongoMovimientoStockRepository(
    MongoContext context,
    SesionMongo sesion) : IMovimientoStockRepository
{
    public Task RegistrarAsync(
        MovimientoStock movimiento,
        CancellationToken cancellationToken = default)
    {
        return context.MovimientosStock.InsertOneAsync(
            sesion.Sesion,
            movimiento,
            cancellationToken: cancellationToken);
    }
}
