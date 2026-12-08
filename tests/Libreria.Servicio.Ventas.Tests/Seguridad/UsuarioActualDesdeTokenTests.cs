using System.Security.Claims;
using Libreria.Servicio.Ventas.Infrastructure.Seguridad;
using Microsoft.AspNetCore.Http;

namespace Libreria.Servicio.Ventas.Tests.Seguridad;

/// <summary>La bitácora toma el Id puro del usuario (claim usuario_id), nunca el sub de Keycloak.</summary>
public class UsuarioActualDesdeTokenTests
{
    [Theory]
    [InlineData(true, "2", "vendedor", 2)]
    [InlineData(true, "15", "jperezr", 15)]
    [InlineData(false, "1", "admin", null)]
    [InlineData(true, "0", "admin", null)]
    [InlineData(true, "-1", "admin", null)]
    [InlineData(true, "a0000000-0000-0000-0000-000000000001", "admin", null)]
    [InlineData(true, " 1", "admin", null)]
    public void LeeElUsuarioIdSoloDeUnaIdentidadAutenticada(bool autenticado, string usuarioId, string nombre, int? esperado)
    {
        var actor = Actor(autenticado, new Claim("usuario_id", usuarioId), new Claim("preferred_username", nombre));

        Assert.Equal(esperado, actor.UsuarioId);
        Assert.Equal(autenticado ? nombre : null, actor.NombreUsuario);
    }

    [Fact]
    public void ConSubPeroSinUsuarioId_NoHayUsuario()
    {
        var actor = Actor(true, new Claim("sub", "a0000000-0000-0000-0000-000000000001"), new Claim("preferred_username", "admin"));

        Assert.Null(actor.UsuarioId);
    }

    [Fact]
    public void SinContexto_NoInventaUnUsuario()
    {
        var actor = new UsuarioActualDesdeToken(new HttpContextAccessor());

        Assert.Null(actor.UsuarioId);
        Assert.Null(actor.NombreUsuario);
        Assert.Null(actor.Iniciales);
    }

    [Theory]
    [InlineData("vendedor", "V")]
    [InlineData("juan.perez", "JP")]
    [InlineData("maria_jose_rojas", "MJ")]
    public void Iniciales_SalenDelNombreDeUsuario(string nombre, string esperadas)
    {
        var actor = Actor(true, new Claim("usuario_id", "2"), new Claim("preferred_username", nombre));

        Assert.Equal(esperadas, actor.Iniciales);
    }

    [Theory]
    [InlineData("Vendedor Mostrador", "VM")]
    [InlineData("Administrador Sistema", "AS")]
    [InlineData("  maría   josé rojas ", "MJ")]
    public void Iniciales_SalenDelNombreCompletoCuandoElTokenLoTrae(string nombreCompleto, string esperadas)
    {
        var actor = Actor(true,
            new Claim("usuario_id", "2"),
            new Claim("preferred_username", "vendedor"),
            new Claim("name", nombreCompleto));

        Assert.Equal(esperadas, actor.Iniciales);
    }

    private static UsuarioActualDesdeToken Actor(bool autenticado, params Claim[] claims)
    {
        var contexto = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(claims, autenticado ? "Bearer" : null))
        };
        return new UsuarioActualDesdeToken(new HttpContextAccessor { HttpContext = contexto });
    }
}
