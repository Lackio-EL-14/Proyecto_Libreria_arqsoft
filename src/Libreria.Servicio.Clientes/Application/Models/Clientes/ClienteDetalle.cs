using Libreria.Servicio.Clientes.Domain;

namespace Libreria.Servicio.Clientes.Application.Models;

public record ClienteDetalle(
    int Id,
    string CiNit,
    string RazonSocial,
    string? Correo,
    bool Estado,
    DateTime FechaCreacion,
    int UsuarioCreacionId,
    DateTime? FechaModificacion,
    int? UsuarioModificacionId)
{
    public static ClienteDetalle Desde(Cliente cliente) => new(
        cliente.ClienteId,
        cliente.CiNit,
        cliente.RazonSocial,
        cliente.Correo,
        cliente.Estado,
        cliente.FechaCreacion,
        cliente.UsuarioCreacionId,
        cliente.FechaModificacion,
        cliente.UsuarioModificacionId);
}
