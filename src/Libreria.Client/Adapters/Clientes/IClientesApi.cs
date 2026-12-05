using Libreria.Client.DTOs.Clientes;
using Libreria.Client.DTOs.Common;

namespace Libreria.Client.Adapters.Clientes;

public interface IClientesApi
{
    Task<IReadOnlyList<ClienteDetalleDto>> ObtenerClientesAsync(FiltroClientes filtro, CancellationToken ct = default);
    Task<ClienteDetalleDto?> ObtenerClienteAsync(int id, CancellationToken ct = default);
    Task<ResultadoApi> RegistrarClienteAsync(ClienteInput input, CancellationToken ct = default);
    Task<ResultadoApi> ActualizarClienteAsync(int id, ClienteInput input, CancellationToken ct = default);
    Task<ResultadoApi> CambiarEstadoClienteAsync(int id, bool activo, CancellationToken ct = default);
}
