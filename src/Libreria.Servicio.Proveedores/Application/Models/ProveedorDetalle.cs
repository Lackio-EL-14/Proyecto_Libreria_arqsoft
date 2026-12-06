using Libreria.Servicio.Proveedores.Domain;

namespace Libreria.Servicio.Proveedores.Application.Models;

public sealed record ProveedorDetalle(
    int Id,
    string Nit,
    string RazonSocial,
    string? Telefono,
    string? Correo,
    bool Estado,
    string? NombreContacto,
    string? CargoContacto,
    string? TelefonoContacto,
    string? CorreoContacto,
    DateTime FechaCreacion,
    int UsuarioCreacionId,
    DateTime? FechaModificacion,
    int? UsuarioModificacionId)
{
    public static ProveedorDetalle Desde(Proveedor p) => new(
        p.ProveedorId,
        p.Nit,
        p.RazonSocial,
        p.Telefono,
        p.Correo,
        p.Estado,
        p.ContactoPrincipal?.Nombre,
        p.ContactoPrincipal?.Cargo,
        p.ContactoPrincipal?.Telefono,
        p.ContactoPrincipal?.Correo,
        p.FechaCreacion,
        p.UsuarioCreacionId,
        p.FechaModificacion,
        p.UsuarioModificacionId);
}
