using Libreria.Servicio.Ventas.Domain;

namespace Libreria.Servicio.Ventas.Application.Ports.Secondary;

/// <summary>Puerto secundario hacia el MS Clientes. Application no conoce HTTP.</summary>
public interface IClientesPort
{
    Task<Result<ClienteParaVenta>> ObtenerAsync(
        int clienteId,
        CancellationToken cancellationToken = default);
}

public sealed record ClienteParaVenta(int Id, string CiNit, string RazonSocial, bool Estado);
