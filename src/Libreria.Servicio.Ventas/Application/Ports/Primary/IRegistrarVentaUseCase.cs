using Libreria.Servicio.Ventas.Application.Models.Ventas;
using Libreria.Servicio.Ventas.Domain;

namespace Libreria.Servicio.Ventas.Application.Ports.Primary;

public interface IRegistrarVentaUseCase
{
    Task<Result<VentaRegistroIniciado>> EjecutarAsync(
        RegistrarVentaInput? input,
        CancellationToken cancellationToken = default);
}
