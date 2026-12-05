using Libreria.Servicio.Clientes.Application.Models;
using Libreria.Servicio.Clientes.Domain;

namespace Libreria.Servicio.Clientes.Application.Ports.Primary;

public interface IClienteService
{
    Task<IReadOnlyList<ClienteDetalle>> ListarAsync(FiltroClientes filtro);
    Task<Result<ClienteDetalle>> ObtenerAsync(int id);
    Task<Result<ClienteDetalle>> RegistrarAsync(ClienteInput input);
    Task<Result<ClienteDetalle>> ActualizarAsync(int id, ClienteInput input);
    Task<Result> CambiarEstadoAsync(int id, bool activo);
}
