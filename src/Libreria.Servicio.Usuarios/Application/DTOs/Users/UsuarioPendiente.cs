namespace Libreria.Servicio.Usuarios.Application.DTOs.Users;

/// <summary>Usuario «Pendiente» y su cuenta en Keycloak, para saber si ya cambió la contraseña temporal.</summary>
public sealed record UsuarioPendiente(int UserId, Guid KeycloakId);
