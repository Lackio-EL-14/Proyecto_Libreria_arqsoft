using Libreria.Servicio.Ventas.Application.Models.Ventas;
using Libreria.Servicio.Ventas.Domain;

namespace Libreria.Servicio.Ventas.Application.Ports.Primary;

public interface IObtenerEstadoVentaUseCase
{
    Task<Result<VentaEstado>> EjecutarAsync(
        int ventaId,
        CancellationToken cancellationToken = default);
}
