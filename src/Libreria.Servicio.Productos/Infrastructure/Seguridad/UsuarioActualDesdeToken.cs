using Libreria.Servicio.Productos.Application.Abstractions;

namespace Libreria.Servicio.Productos.Infrastructure.Seguridad;

/// <summary>
/// Identidad de auditoría obtenida exclusivamente del JWT validado.
/// </summary>
public sealed class UsuarioActualDesdeToken(
    IHttpContextAccessor accessor) : IUsuarioActual
{
    private System.Security.Claims.ClaimsPrincipal? Principal =>
        accessor.HttpContext?.User is
            { Identity.IsAuthenticated: true } user ? user : null;

    public int? UsuarioId =>
        int.TryParse(
            Principal?.FindFirst("usuario_id")?.Value,
            out var id)
        && id > 0 ? id : null;

    public string? NombreUsuario =>
        Principal?.FindFirst("preferred_username")?.Value;

    public string? Iniciales =>
        string.IsNullOrWhiteSpace(NombreUsuario) ? null
        : new string(NombreUsuario
            .Split(new[] { ' ', '.', '_', '-' },
                StringSplitOptions.RemoveEmptyEntries)
            .Take(2)
            .Select(p => char.ToUpperInvariant(p[0]))
            .ToArray());
}
