using System.Text.Json;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.Tokens;

namespace Libreria.Servicio.Proveedores.Infrastructure.Seguridad;

public static class SeguridadJwtExtensions
{
    public const string Seccion = "Keycloak";
    public const string SoloAdministrador = "SoloAdministrador";
    public const string GestionClientes = "GestionClientes";
    public const string RolAdministrador = "Administrador";
    public const string RolVendedor = "Vendedor";

    public static IServiceCollection AddSeguridadJwt(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment entorno)
    {
        var authority = RequireConfig(configuration[$"{Seccion}:Authority"], "Keycloak:Authority");
        var audience = RequireConfig(configuration[$"{Seccion}:Audience"], "Keycloak:Audience");

        services
            .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options => ConfigureJwtOptions(options, authority, audience, entorno));

        services.AddAuthorization(ConfigureAuthorizationPolicies);

        return services;
    }

    private static void ConfigureJwtOptions(
        JwtBearerOptions options,
        string authority,
        string audience,
        IHostEnvironment entorno)
    {
        options.Authority = authority;
        options.Audience = audience;
        options.MapInboundClaims = false;
        options.RequireHttpsMetadata = !entorno.IsDevelopment();
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = authority,
            ValidateAudience = true,
            ValidAudience = audience,
            ValidateLifetime = true,
            RequireExpirationTime = true,
            RequireSignedTokens = true,
            ValidateIssuerSigningKey = true,
            ClockSkew = TimeSpan.FromSeconds(30),
            ValidAlgorithms = [SecurityAlgorithms.RsaSha256],
            NameClaimType = ClaimsUsuario.NombreUsuario,
            RoleClaimType = "roles"
        };
        options.Events = new JwtBearerEvents
        {
            OnTokenValidated = ExigirUsuarioId,
            OnChallenge = ResponderNoAutenticadoAsync,
            OnForbidden = ResponderSinPermisoAsync
        };
    }

    private static void ConfigureAuthorizationPolicies(AuthorizationOptions options)
    {
        options.FallbackPolicy = new AuthorizationPolicyBuilder(JwtBearerDefaults.AuthenticationScheme)
            .RequireAuthenticatedUser()
            .Build();

        options.AddPolicy(SoloAdministrador, politica => politica.RequireRole(RolAdministrador));
        options.AddPolicy(GestionClientes, politica => politica.RequireRole(RolAdministrador, RolVendedor));
    }

    private static Task ExigirUsuarioId(TokenValidatedContext context)
    {
        if (context.Principal.ObtenerUsuarioId() is null)
        {
            context.Fail(new UsuarioNoIdentificadoException());
        }

        return Task.CompletedTask;
    }

    private static Task ResponderNoAutenticadoAsync(JwtBearerChallengeContext context)
    {
        context.HandleResponse();
        context.Response.Headers.WWWAuthenticate = BuildWwwAuthenticateHeader(context.AuthenticateFailure);

        return WriteProblemAsync(
            context.HttpContext,
            StatusCodes.Status401Unauthorized,
            "No autenticado.",
            ResolveAuthFailureDetail(context.AuthenticateFailure));
    }

    private static string BuildWwwAuthenticateHeader(Exception? failure)
    {
        if (failure is null)
        {
            return "Bearer";
        }

        return failure is SecurityTokenExpiredException
            ? "Bearer error=\"invalid_token\", error_description=\"The token expired\""
            : "Bearer error=\"invalid_token\"";
    }

    private static string ResolveAuthFailureDetail(Exception? failure)
    {
        if (failure is null)
        {
            return "Falta el token de acceso (Authorization: Bearer).";
        }

        return ResolveTokenErrorDetail(failure);
    }

    private static string ResolveTokenErrorDetail(Exception failure)
    {
        if (failure is UsuarioNoIdentificadoException)
        {
            return UsuarioNoIdentificadoException.Mensaje;
        }

        return failure is SecurityTokenExpiredException
            ? "El token de acceso venció. Inicie sesión de nuevo."
            : "El token de acceso no es válido (firma, emisor o audiencia).";
    }

    private static Task ResponderSinPermisoAsync(ForbiddenContext context) =>
        WriteProblemAsync(
            context.HttpContext,
            StatusCodes.Status403Forbidden,
            "Acceso denegado.",
            "Su rol no tiene permiso para esta operación.");

    private static Task WriteProblemAsync(HttpContext http, int status, string title, string detail)
    {
        http.Response.StatusCode = status;
        http.Response.ContentType = "application/problem+json";
        var problem = new ProblemDetails { Status = status, Title = title, Detail = detail };
        return http.Response.WriteAsync(JsonSerializer.Serialize(problem, JsonSerializerOptions.Web));
    }

    private static string RequireConfig(string? valor, string clave) =>
        string.IsNullOrWhiteSpace(valor)
            ? throw new InvalidOperationException($"Falta configurar {clave} (ver docs/contratos/keycloak.md).")
            : valor.TrimEnd('/');
}

public sealed class UsuarioNoIdentificadoException() : Exception(Mensaje)
{
    public const string Mensaje =
        "El token no identifica al usuario (falta usuario_id). Cierre la sesión e ingrese de nuevo.";
}
