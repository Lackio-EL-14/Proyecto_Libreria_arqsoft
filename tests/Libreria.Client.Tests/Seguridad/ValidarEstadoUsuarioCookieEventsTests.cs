using System.Globalization;
using System.Security.Claims;
using Libreria.Client.Adapters.Usuarios;
using Libreria.Client.DTOs.Usuarios;
using Libreria.Client.Seguridad;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Libreria.Client.Tests.Seguridad;

/// <summary>
/// US-172: la sesión se valida por el Id puro del usuario (claim <c>usuario_id</c>). Una sesión abierta antes
/// de que Keycloak emitiera ese claim se cierra con el motivo «vencida» y el usuario vuelve a ingresar.
/// </summary>
public sealed class ValidarEstadoUsuarioCookieEventsTests
{
    [Fact]
    public async Task UsuarioActivo_ConsultaLaSesionPorSuUsuarioId()
    {
        var usuarios = new UsuariosApiDeSesion(activa: true);
        var contexto = Contexto(new Claim("sub", Guid.NewGuid().ToString()), new Claim("usuario_id", "2"));

        await Crear(usuarios).ValidatePrincipal(contexto);

        Assert.Equal(2, usuarios.UltimoUsuarioId);
        Assert.NotNull(contexto.Principal);
        Assert.False(contexto.HttpContext.Items.ContainsKey(MotivosSesion.ClaveItem));
    }

    [Fact]
    public async Task SesionSinUsuarioId_SeCierraComoVencida_SinLlamarAUsuarios()
    {
        var usuarios = new UsuariosApiDeSesion(activa: true);
        var contexto = Contexto(new Claim("sub", Guid.NewGuid().ToString()));

        await Crear(usuarios).ValidatePrincipal(contexto);

        Assert.Null(usuarios.UltimoUsuarioId);
        Assert.Null(contexto.Principal);
        Assert.Equal(MotivosSesion.Vencida, contexto.HttpContext.Items[MotivosSesion.ClaveItem]);
    }

    [Fact]
    public async Task UsuarioDadoDeBaja_SeCierraComoInactiva()
    {
        var usuarios = new UsuariosApiDeSesion(activa: false);
        var contexto = Contexto(new Claim("usuario_id", "5"));

        await Crear(usuarios).ValidatePrincipal(contexto);

        Assert.Equal(5, usuarios.UltimoUsuarioId);
        Assert.Null(contexto.Principal);
        Assert.Equal(MotivosSesion.Inactiva, contexto.HttpContext.Items[MotivosSesion.ClaveItem]);
    }

    private static ValidarEstadoUsuarioCookieEvents Crear(IUsuariosApi usuarios) =>
        new(
            usuarios,
            new MemoryCache(new MemoryCacheOptions()),
            Options.Create(new SesionActivaOptions()),
            TimeProvider.System,
            NullLogger<ValidarEstadoUsuarioCookieEvents>.Instance);

    private static CookieValidatePrincipalContext Contexto(params Claim[] claims)
    {
        var servicios = new ServiceCollection();
        servicios.AddLogging();
        servicios.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie();
        var http = new DefaultHttpContext { RequestServices = servicios.BuildServiceProvider() };

        var propiedades = new AuthenticationProperties();
        propiedades.StoreTokens(
        [
            new AuthenticationToken { Name = "access_token", Value = "token-de-prueba" },
            new AuthenticationToken
            {
                Name = "expires_at",
                Value = DateTimeOffset.UtcNow.AddMinutes(30).ToString("o", CultureInfo.InvariantCulture)
            }
        ]);

        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, "Prueba"));
        var esquema = new AuthenticationScheme(
            CookieAuthenticationDefaults.AuthenticationScheme, null, typeof(CookieAuthenticationHandler));
        var ticket = new AuthenticationTicket(principal, propiedades, esquema.Name);

        return new CookieValidatePrincipalContext(http, esquema, new CookieAuthenticationOptions(), ticket);
    }

    private sealed class UsuariosApiDeSesion(bool activa) : IUsuariosApi
    {
        public int? UltimoUsuarioId { get; private set; }

        public Task<bool> SesionActivaAsync(int usuarioId, CancellationToken cancellationToken = default)
        {
            UltimoUsuarioId = usuarioId;
            return Task.FromResult(activa);
        }

        public Task<IReadOnlyDictionary<int, string>> ObtenerNombresAsync(IEnumerable<int> usuarioIds, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyDictionary<Guid, string>> ObtenerNombresPorSubAsync(IEnumerable<Guid> subs, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<UserListItemDto>> ObtenerUsuariosAsync(string? estado = null, string? orden = null, bool descendente = false, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<string>> ObtenerRolesAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<CreateUserResultDto?> CrearUsuarioAsync(CreateUserRequestDto request, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task CambiarContrasenaAsync(ChangePasswordRequestDto request, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task DarDeBajaUsuarioAsync(int usuarioId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }
}
