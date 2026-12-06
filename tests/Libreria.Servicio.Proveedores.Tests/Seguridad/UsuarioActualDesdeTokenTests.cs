using System.Security.Claims;
using Libreria.Servicio.Proveedores.Infrastructure.Seguridad;
using Microsoft.AspNetCore.Http;

namespace Libreria.Servicio.Proveedores.Tests.Seguridad;

public class UsuarioActualDesdeTokenTests
{
    [Theory]
    [InlineData(true, "2", "vendedor", 2)]
    [InlineData(false, "1", "admin", null)]
    [InlineData(true, "invalido", "admin", null)]
    [InlineData(true, "0", "admin", null)]
    [InlineData(true, "-3", "admin", null)]
    public void Reads_authenticated_usuario_id_claim_and_ignores_headers(
        bool authenticated,
        string usuarioIdClaim,
        string username,
        int? expectedId)
    {
        var context = new DefaultHttpContext
        {
            User = CreatePrincipal(authenticated, usuarioIdClaim, username)
        };
        context.Request.Headers["X-Usuario-Id"] = "99";
        var actor = new UsuarioActualDesdeToken(new HttpContextAccessor { HttpContext = context });

        Assert.Equal(expectedId, actor.UsuarioId);
        Assert.Equal(authenticated ? username : null, actor.NombreUsuario);
    }

    [Fact]
    public void Does_not_fall_back_to_sub_claim_when_usuario_id_is_absent()
    {
        var context = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(
                [new Claim("sub", Guid.NewGuid().ToString()), new Claim("preferred_username", "admin")],
                "Bearer"))
        };
        var actor = new UsuarioActualDesdeToken(new HttpContextAccessor { HttpContext = context });

        Assert.Null(actor.UsuarioId);
    }

    [Fact]
    public void SinContextoNoInventaAdministrador()
    {
        var actor = new UsuarioActualDesdeToken(new HttpContextAccessor());

        Assert.Null(actor.UsuarioId);
        Assert.Null(actor.NombreUsuario);
        Assert.Null(actor.Iniciales);
    }

    [Fact]
    public void ConsultaLaIdentidadActualEnCadaPeticion()
    {
        var accessor = new HttpContextAccessor { HttpContext = new DefaultHttpContext() };
        var actor = new UsuarioActualDesdeToken(accessor);

        accessor.HttpContext.User = CreatePrincipal(true, "1", "admin");
        Assert.Equal(1, actor.UsuarioId);
        Assert.Equal("admin", actor.NombreUsuario);

        accessor.HttpContext.User = CreatePrincipal(true, "2", "vendedor");
        Assert.Equal(2, actor.UsuarioId);
        Assert.Equal("vendedor", actor.NombreUsuario);
    }

    private static ClaimsPrincipal CreatePrincipal(bool authenticated, string usuarioId, string username) =>
        new(new ClaimsIdentity(
            [new Claim("usuario_id", usuarioId), new Claim("preferred_username", username)],
            authenticated ? "Bearer" : null));
}
