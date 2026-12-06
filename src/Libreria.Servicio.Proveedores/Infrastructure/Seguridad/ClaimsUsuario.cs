using System.Globalization;
using System.Security.Claims;

namespace Libreria.Servicio.Proveedores.Infrastructure.Seguridad;

public static class ClaimsUsuario
{
    public const string UsuarioId = "usuario_id";
    public const string NombreUsuario = "preferred_username";

    public static int? ObtenerUsuarioId(this ClaimsPrincipal? principal) =>
        int.TryParse(principal?.FindFirst(UsuarioId)?.Value, NumberStyles.None, CultureInfo.InvariantCulture, out var id)
            && id > 0
            ? id
            : null;
}
