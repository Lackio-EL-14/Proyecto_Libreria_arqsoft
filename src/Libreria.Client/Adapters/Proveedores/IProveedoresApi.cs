using Libreria.Client.DTOs.Common;
using Libreria.Client.DTOs.Proveedores;

namespace Libreria.Client.Adapters.Proveedores;

public interface IProveedoresApi
{
    Task<IReadOnlyList<ProveedorDetalleDto>> ObtenerProveedoresAsync(
        FiltroProveedores filtro,
        CancellationToken cancellationToken = default);

    Task<ProveedorDetalleDto?> ObtenerProveedorAsync(
        int id,
        CancellationToken cancellationToken = default);

    Task<ResultadoApi> RegistrarProveedorAsync(
        ProveedorInput input,
        CancellationToken cancellationToken = default);

    Task<ResultadoApi> ActualizarProveedorAsync(
        int id,
        ProveedorInput input,
        CancellationToken cancellationToken = default);

    Task<ResultadoApi> CambiarEstadoProveedorAsync(
        int id,
        bool activo,
        CancellationToken cancellationToken = default);
}
