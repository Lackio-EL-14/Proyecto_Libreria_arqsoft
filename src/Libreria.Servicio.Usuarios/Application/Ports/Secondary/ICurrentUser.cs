namespace Libreria.Servicio.Usuarios.Application.Ports.Secondary;

/// <summary>
/// Quién está operando. <see cref="UserId"/> es el Id puro del usuario en este MS (claim
/// <c>usuario_id</c> del token): es el que guarda la bitácora.
/// </summary>
public interface ICurrentUser
{
    int? UserId { get; }

    /// <summary>
    /// Id del usuario en Keycloak (claim <c>sub</c>). Solo para operar sobre su cuenta en el proveedor
    /// de identidad (por ejemplo, fijar la contraseña); nunca para auditar.
    /// </summary>
    Guid? KeycloakId { get; }

    string? Username { get; }
}
