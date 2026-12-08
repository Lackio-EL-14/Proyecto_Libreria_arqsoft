using System.Security.Claims;
using Libreria.Servicio.Proveedores.Application.Ports.Secondary;

namespace Libreria.Servicio.Proveedores.Infrastructure.Seguridad;

public sealed class UsuarioActualDesdeToken(IHttpContextAccessor accessor) : IUsuarioActual
{
    private static readonly char[] Separators = [' ', '.', '_', '-'];

    private ClaimsPrincipal? Principal =>
        accessor.HttpContext?.User is { Identity.IsAuthenticated: true } user ? user : null;

    public int? UsuarioId => Principal.ObtenerUsuarioId();

    public string? NombreUsuario => Principal?.FindFirst(ClaimsUsuario.NombreUsuario)?.Value;

    public string? Iniciales => BuildInitials(NombreUsuario);

    private static string? BuildInitials(string? username) =>
        string.IsNullOrWhiteSpace(username)
            ? null
            : new string(username
                .Split(Separators, StringSplitOptions.RemoveEmptyEntries)
                .Take(2)
                .Select(part => char.ToUpperInvariant(part[0]))
                .ToArray());
}
