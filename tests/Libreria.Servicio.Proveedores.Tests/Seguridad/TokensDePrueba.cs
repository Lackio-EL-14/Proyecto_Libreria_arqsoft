using System.Net.Http.Headers;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

namespace Libreria.Servicio.Proveedores.Tests.Seguridad;

public static class TokensDePrueba
{
    public const string Emisor = "http://localhost:8080/realms/libreria";
    public const string Audiencia = "libreria-api";
    public const int UsuarioIdAdmin = 1;
    public const int UsuarioIdVendedor = 2;

    private static readonly RsaSecurityKey Clave = NewKey("clave-del-realm-de-prueba");
    private static readonly RsaSecurityKey ClaveAjena = NewKey("clave-ajena");

    public static string Admin() => Crear(UsuarioIdAdmin, "admin", ["Administrador"]);

    public static string Vendedor() => Crear(UsuarioIdVendedor, "vendedor", ["Vendedor"]);

    public static string SinUsuarioId() => Crear(null, "anonimo", ["Administrador"]);

    public static string ConUsuarioId(object usuarioId) => Crear(usuarioId, "admin", ["Administrador"]);

    public static string Vencido() =>
        Crear(UsuarioIdAdmin, "admin", ["Administrador"], emitido: DateTime.UtcNow.AddHours(-2), vence: DateTime.UtcNow.AddMinutes(-5));

    public static string AudienciaEquivocada() => Crear(UsuarioIdAdmin, "admin", ["Administrador"], audiencia: "otra-api");

    public static string EmisorEquivocado() =>
        Crear(UsuarioIdAdmin, "admin", ["Administrador"], emisor: "http://localhost:8080/realms/master");

    public static string FirmadoConOtraClave() => Crear(UsuarioIdAdmin, "admin", ["Administrador"], clave: ClaveAjena);

    public static string FirmaAlterada()
    {
        var token = Admin();
        var signatureStart = token.LastIndexOf('.') + 1;
        var position = signatureStart + (token.Length - signatureStart) / 2;
        var replacement = token[position] == 'A' ? 'B' : 'A';
        return string.Concat(token.AsSpan(0, position), replacement.ToString(), token.AsSpan(position + 1));
    }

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
        var now = emitido ?? DateTime.UtcNow;
        var claims = BuildClaims(usuarioId, usuario, roles, audiencia);

        return new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = emisor,
            IssuedAt = now,
            NotBefore = now,
            Expires = vence ?? now.AddMinutes(60),
            Claims = claims,
            SigningCredentials = new SigningCredentials(clave ?? Clave, SecurityAlgorithms.RsaSha256)
        });
    }

    public static AuthenticationHeaderValue Bearer(string token) => new("Bearer", token);

    public static IServiceCollection UsarJwtDePrueba(this IServiceCollection servicios) =>
        servicios.PostConfigure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, opciones =>
        {
            var configuracion = new OpenIdConnectConfiguration { Issuer = Emisor };
            configuracion.SigningKeys.Add(Clave);
            opciones.ConfigurationManager = new StaticConfigurationManager<OpenIdConnectConfiguration>(configuracion);
        });

    private static Dictionary<string, object> BuildClaims(
        object? usuarioId,
        string usuario,
        string[] roles,
        string? audiencia)
    {
        var claims = new Dictionary<string, object>
        {
            ["sub"] = Guid.NewGuid().ToString(),
            ["preferred_username"] = usuario,
            ["name"] = usuario,
            ["roles"] = roles
        };
        if (usuarioId is not null)
        {
            claims["usuario_id"] = usuarioId;
        }

        if (audiencia is not null)
        {
            claims["aud"] = audiencia;
        }

        return claims;
    }

    private static RsaSecurityKey NewKey(string id) => new(RSA.Create(2048)) { KeyId = id };
}
