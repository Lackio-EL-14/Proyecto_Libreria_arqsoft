using Libreria.Servicio.Usuarios.Application.Ports.Secondary;

namespace Libreria.Servicio.Usuarios.Tests.TestDoubles;

public sealed class FakeCurrentUser : ICurrentUser
{
    /// <summary>Id puro del usuario (claim usuario_id).</summary>
    public int? UserId { get; set; }

    /// <summary>Id del usuario en Keycloak (claim sub).</summary>
    public Guid? KeycloakId { get; set; }

    public string? Username { get; set; }
}
