using System.Net.Http.Headers;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

namespace Libreria.Servicio.Reportes.Tests.Seguridad;

/// <summary>
/// Tokens RS256 como los de Keycloak, firmados con una clave local. El servicio bajo prueba conserva
/// toda su validación (emisor, audiencia, vencimiento, firma, usuario_id); solo cambia de dónde salen
/// las claves públicas: de esta clave y no del JWKS del realm.
/// </summary>
public static class TokensDePrueba
{
    public const string Emisor = "http://localhost:8080/realms/libreria";
    public const string Audiencia = "libreria-api";

    /// <summary>Ids puros de la semilla (docs/planning_sagas.md, sección 3.7).</summary>
    public const int UsuarioIdAdmin = 1;
    public const int UsuarioIdVendedor = 2;

    private static readonly RsaSecurityKey Clave = NuevaClave("clave-del-realm-de-prueba");
    private static readonly RsaSecurityKey ClaveAjena = NuevaClave("clave-ajena");

    public static string Admin() => Crear(UsuarioIdAdmin, "admin", ["Administrador"]);

    public static string Vendedor() => Crear(UsuarioIdVendedor, "vendedor", ["Vendedor"]);

    public static string Vencido() =>
        Crear(UsuarioIdAdmin, "admin", ["Administrador"], emitido: DateTime.UtcNow.AddHours(-2), vence: DateTime.UtcNow.AddMinutes(-5));

    public static string AudienciaEquivocada() => Crear(UsuarioIdAdmin, "admin", ["Administrador"], audiencia: "otra-api");

    public static string EmisorEquivocado() =>
        Crear(UsuarioIdAdmin, "admin", ["Administrador"], emisor: "http://localhost:8080/realms/master");

    public static string FirmadoConOtraClave() => Crear(UsuarioIdAdmin, "admin", ["Administrador"], clave: ClaveAjena);

    /// <summary>Token válido de Keycloak, pero sin el claim usuario_id (como antes de US-172).</summary>
    public static string SinUsuarioId() => Crear(null, "admin", ["Administrador"]);

    /// <summary>Token con un usuario_id que no es un entero positivo.</summary>
    public static string ConUsuarioId(object usuarioId) => Crear(usuarioId, "admin", ["Administrador"]);

    public static string Crear(
        object? usuarioId,
        string usuario,
        string[] roles,
        string? audiencia = Audiencia,
        string emisor = Emisor,
        DateTime? emitido = null,
        DateTime? vence = null,
        RsaSecurityKey? clave = null)
    {
        var ahora = emitido ?? DateTime.UtcNow;
        var claims = new Dictionary<string, object>
        {
            // El sub de Keycloak sigue viajando, pero la bitácora no lo usa.
            ["sub"] = Guid.NewGuid().ToString(),
            ["preferred_username"] = usuario,
            ["name"] = usuario,
            ["roles"] = roles
        };
        if (usuarioId is not null)
        {
            // Keycloak lo emite como número JSON (mapper con jsonType int).
            claims["usuario_id"] = usuarioId;
        }

        if (audiencia is not null)
        {
            claims["aud"] = audiencia;
        }

        return new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = emisor,
            IssuedAt = ahora,
            NotBefore = ahora,
            Expires = vence ?? ahora.AddMinutes(60),
            Claims = claims,
            SigningCredentials = new SigningCredentials(clave ?? Clave, SecurityAlgorithms.RsaSha256)
        });
    }

    public static AuthenticationHeaderValue Bearer(string token) => new("Bearer", token);

    /// <summary>Hace que el JwtBearer del servicio confíe en <see cref="Clave"/> en lugar del JWKS de Keycloak.</summary>
    public static IServiceCollection UsarJwtDePrueba(this IServiceCollection servicios) =>
        servicios.PostConfigure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, opciones =>
        {
            var configuracion = new OpenIdConnectConfiguration { Issuer = Emisor };
            configuracion.SigningKeys.Add(Clave);
            opciones.ConfigurationManager = new StaticConfigurationManager<OpenIdConnectConfiguration>(configuracion);
        });

    private static RsaSecurityKey NuevaClave(string id) => new(RSA.Create(2048)) { KeyId = id };
}
