using System.Security.Claims;
using Libreria.Servicio.Usuarios.Application.Ports.Secondary;

namespace Libreria.Servicio.Usuarios.Infrastructure.Seguridad;

/// <summary>
/// Adaptador de <see cref="ICurrentUser"/> que lee la identidad del JWT de Keycloak ya validado
/// por <c>AddSeguridadJwt</c>: <c>usuario_id</c> → <see cref="UserId"/> (Id puro, el de la bitácora),
/// <c>sub</c> → <see cref="KeycloakId"/> (solo para operar en Keycloak) y <c>preferred_username</c>
/// → <see cref="Username"/>. Nunca confía en cabeceras.
/// </summary>
public sealed class UsuarioActualDesdeToken : ICurrentUser
{
    private readonly IHttpContextAccessor _httpContextAccessor;

    public UsuarioActualDesdeToken(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    public int? UserId => Principal.ObtenerUsuarioId();

    public Guid? KeycloakId =>
        Guid.TryParse(Principal?.FindFirst("sub")?.Value, out var sub) && sub != Guid.Empty ? sub : null;

    public string? Username => Principal?.FindFirst(ClaimsUsuario.NombreUsuario)?.Value;

    private ClaimsPrincipal? Principal =>
        _httpContextAccessor.HttpContext?.User is { Identity.IsAuthenticated: true } usuario ? usuario : null;
}
