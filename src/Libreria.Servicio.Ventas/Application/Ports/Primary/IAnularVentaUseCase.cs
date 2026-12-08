using Libreria.Servicio.Ventas.Application.Models.Ventas;
using Libreria.Servicio.Ventas.Domain;

namespace Libreria.Servicio.Ventas.Application.Ports.Primary;

public interface IAnularVentaUseCase
{
    Task<Result<VentaAnulacionIniciada>> EjecutarAsync(
        int ventaId,
        AnularVentaInput? input,
        CancellationToken cancellationToken = default);
}
