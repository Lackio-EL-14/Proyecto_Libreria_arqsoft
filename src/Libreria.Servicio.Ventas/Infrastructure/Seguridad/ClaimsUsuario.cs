using System.Globalization;
using System.Security.Claims;

namespace Libreria.Servicio.Ventas.Infrastructure.Seguridad;

/// <summary>Lectura de los claims del token de Keycloak que usa la bitácora (sprint final).</summary>
public static class ClaimsUsuario
{
    /// <summary>Id puro del usuario en el MS Usuarios (atributo de Keycloak, US-172).</summary>
    public const string UsuarioId = "usuario_id";

    public const string NombreUsuario = "preferred_username";

    /// <summary>Nombre completo de la persona («Vendedor Mostrador»): de él salen las iniciales del comprobante.</summary>
    public const string NombreCompleto = "name";

    /// <summary>El <c>usuario_id</c> del token si es un entero positivo; si falta o no es válido, <c>null</c>.</summary>
    public static int? ObtenerUsuarioId(this ClaimsPrincipal? principal) =>
        int.TryParse(principal?.FindFirst(UsuarioId)?.Value, NumberStyles.None, CultureInfo.InvariantCulture, out var id)
            && id > 0
            ? id
            : null;
}
