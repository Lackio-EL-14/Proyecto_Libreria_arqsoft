using Libreria.Servicio.Proveedores.Application.Models;
using Libreria.Servicio.Proveedores.Domain;

namespace Libreria.Servicio.Proveedores.Application.Ports.Primary;

public interface IProveedorService
{
    Task<IReadOnlyList<ProveedorDetalle>> ListarAsync(FiltroProveedores filtro);
    Task<Result<ProveedorDetalle>> ObtenerAsync(int id);
    Task<Result<ProveedorDetalle>> RegistrarAsync(ProveedorInput input);
    Task<Result<ProveedorDetalle>> ActualizarAsync(int id, ProveedorInput input);
    Task<Result> CambiarEstadoAsync(int id, bool activo);
}
