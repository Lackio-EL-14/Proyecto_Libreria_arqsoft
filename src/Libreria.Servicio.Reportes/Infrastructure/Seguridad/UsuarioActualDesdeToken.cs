using System.Security.Claims;
using Libreria.Servicio.Reportes.Application.Abstractions;

namespace Libreria.Servicio.Reportes.Infrastructure.Seguridad;

/// <summary>
/// Adaptador del puerto <see cref="IUsuarioActual"/> para HTTP: la identidad de la bitácora sale
/// exclusivamente del JWT validado, del claim <c>usuario_id</c> (nunca del <c>sub</c> de Keycloak).
/// </summary>
public sealed class UsuarioActualDesdeToken(IHttpContextAccessor accessor) : IUsuarioActual
{
    private ClaimsPrincipal? Principal =>
        accessor.HttpContext?.User is { Identity.IsAuthenticated: true } user ? user : null;

    public int? UsuarioId => Principal.ObtenerUsuarioId();

    public string? NombreUsuario => Principal?.FindFirst(ClaimsUsuario.NombreUsuario)?.Value;

    public string? Iniciales => string.IsNullOrWhiteSpace(NombreUsuario) ? null
        : new string(NombreUsuario.Split([' ', '.', '_', '-'], StringSplitOptions.RemoveEmptyEntries)
            .Take(2).Select(parte => char.ToUpperInvariant(parte[0])).ToArray());
}
