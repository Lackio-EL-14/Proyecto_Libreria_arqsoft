using System.Security.Claims;
using Libreria.Servicio.Ventas.Application.Ports.Secondary;

namespace Libreria.Servicio.Ventas.Infrastructure.Seguridad;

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

    /// <summary>
    /// Iniciales de la persona (claim <c>name</c>: «Vendedor Mostrador» → «VM»); si el token no trae el nombre
    /// completo, salen del nombre de usuario. El comprobante nunca muestra el nombre completo.
    /// </summary>
    public string? Iniciales => CalcularIniciales(
        Principal?.FindFirst(ClaimsUsuario.NombreCompleto)?.Value is { Length: > 0 } nombre
        && !string.IsNullOrWhiteSpace(nombre)
            ? nombre
            : NombreUsuario);

    private static string? CalcularIniciales(string? nombre) => string.IsNullOrWhiteSpace(nombre) ? null
        : new string(nombre.Split([' ', '.', '_', '-'], StringSplitOptions.RemoveEmptyEntries)
            .Take(2).Select(parte => char.ToUpperInvariant(parte[0])).ToArray());
}
