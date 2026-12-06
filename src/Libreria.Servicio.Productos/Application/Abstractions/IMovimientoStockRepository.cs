using Libreria.Servicio.Productos.Domain.Entities;

namespace Libreria.Servicio.Productos.Application.Abstractions;

public interface IMovimientoStockRepository
{
    Task RegistrarAsync(
        MovimientoStock movimiento,
        CancellationToken cancellationToken = default);
}
