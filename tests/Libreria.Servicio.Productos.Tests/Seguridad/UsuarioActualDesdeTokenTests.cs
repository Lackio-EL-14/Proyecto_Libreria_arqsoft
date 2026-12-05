using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Libreria.Servicio.Productos.Infrastructure.Seguridad;

namespace Libreria.Servicio.Productos.Tests.Seguridad;

public class UsuarioActualDesdeTokenTests
{
    [Theory]
    [InlineData(true, "2", "vendedor", 2)]
    [InlineData(true, "1", "admin", 1)]
    [InlineData(false, "1", "admin", null)]
    [InlineData(true, "invalido", "admin", null)]
    [InlineData(true, "0", "admin", null)]
    [InlineData(true, "-1", "admin", null)]
    [InlineData(true, null, "admin", null)]
    [InlineData(true, "", "admin", null)]
    public void LeeSoloIdentidadAutenticada(
        bool autenticado,
        string? usuarioId,
        string nombre,
        int? esperado)
    {
        var context = new DefaultHttpContext();

        var claims = new List<Claim>
        {
            new("sub", Guid.NewGuid().ToString()),
            new("preferred_username", nombre)
        };

        if (usuarioId is not null)
            claims.Add(new Claim("usuario_id", usuarioId));

        context.User = new ClaimsPrincipal(
            new ClaimsIdentity(
                claims,
                autenticado ? "Bearer" : null));

        // Una cabecera HTTP no puede suplantar al usuario.
        context.Request.Headers["X-Usuario-Id"] = "999";

        var actor = new UsuarioActualDesdeToken(
            new HttpContextAccessor { HttpContext = context });

        Assert.Equal(esperado, actor.UsuarioId);
        Assert.Equal(
            autenticado ? nombre : null,
            actor.NombreUsuario);
    }

    [Fact]
    public void SinContextoNoInventaAdministrador()
    {
        var actor = new UsuarioActualDesdeToken(
            new HttpContextAccessor());

        Assert.Null(actor.UsuarioId);
        Assert.Null(actor.NombreUsuario);
        Assert.Null(actor.Iniciales);
    }

    [Fact]
    public void ConsultaLaIdentidadActualEnCadaPeticion()
    {
        var accessor = new HttpContextAccessor
        {
            HttpContext = new DefaultHttpContext()
        };

        var actor = new UsuarioActualDesdeToken(accessor);

        foreach (var (id, nombre) in new[]
        {
            (1, "admin"),
            (2, "vendedor")
        })
        {
            accessor.HttpContext.User = new ClaimsPrincipal(
                new ClaimsIdentity(
                    new[]
                    {
                        new Claim("sub", Guid.NewGuid().ToString()),
                        new Claim("usuario_id", id.ToString()),
                        new Claim("preferred_username", nombre)
                    },
                    "Bearer"));

            Assert.Equal<int?>(id, actor.UsuarioId);
            Assert.Equal(nombre, actor.NombreUsuario);
        }
    }
}
