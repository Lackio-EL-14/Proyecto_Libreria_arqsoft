using System.Security.Claims;
using Libreria.Servicio.Productos.Application.Abstractions;
using Libreria.Servicio.Productos.Application.Mensajeria;
using Libreria.Servicio.Productos.Application.Mensajeria.Eventos;
using Libreria.Servicio.Productos.Infrastructure.Mensajeria;
using Libreria.Servicio.Productos.Infrastructure.Seguridad;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace Libreria.Servicio.Productos.Tests.Seguridad;

public sealed class UsuarioActualContextualTests
{
    private static HttpContextAccessor CrearAccessor(
        bool autenticado = true)
    {
        var identidad = new ClaimsIdentity(
        [
            new Claim("usuario_id", "1"),
            new Claim("preferred_username", "admin_sistema")
        ], autenticado ? "Pruebas" : null);

        return new HttpContextAccessor
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(identidad)
            }
        };
    }

    private static MensajeSaga CrearMensaje(
        int usuarioId = 2,
        string nombre = "vendedor")
    {
        var salida = MensajeSalida.Crear(
            RoutingKeysSaga.VentaRegistrada,
            new VentaRegistrada(
                Guid.NewGuid(),
                4,
                usuarioId,
                nombre,
                DateTime.UtcNow,
                [
                    new LineaEvento(
                        "6750d0000000000000000001", 10)
                ]));

        return MensajeSaga.Crear(
            salida.RoutingKey,
            salida.ContenidoJson).Valor;
    }

    [Fact]
    public void Sin_mensaje_utiliza_el_usuario_del_token()
    {
        var contexto = new ContextoMensaje();

        var usuario = new UsuarioActualContextual(
            contexto,
            new UsuarioActualDesdeToken(CrearAccessor()),
            new UsuarioActualDesdeMensaje(contexto));

        Assert.Equal(1, usuario.UsuarioId);
        Assert.Equal("admin_sistema", usuario.NombreUsuario);
        Assert.Equal("AS", usuario.Iniciales);
    }

    [Fact]
    public void Sin_mensaje_ni_autenticacion_no_devuelve_identidad()
    {
        var contexto = new ContextoMensaje();

        var usuario = new UsuarioActualContextual(
            contexto,
            new UsuarioActualDesdeToken(
                CrearAccessor(autenticado: false)),
            new UsuarioActualDesdeMensaje(contexto));

        Assert.Null(usuario.UsuarioId);
        Assert.Null(usuario.NombreUsuario);
        Assert.Null(usuario.Iniciales);
    }

    [Fact]
    public void Contexto_establecido_despues_de_crear_adaptador_utiliza_el_evento()
    {
        var contexto = new ContextoMensaje();

        var usuario = new UsuarioActualContextual(
            contexto,
            new UsuarioActualDesdeToken(
                new HttpContextAccessor()),
            new UsuarioActualDesdeMensaje(contexto));

        // El despachador puede resolver el usuario
        // antes de que exista el contexto del mensaje.
        Assert.Null(usuario.UsuarioId);

        contexto.Establecer(CrearMensaje());

        Assert.Equal(2, usuario.UsuarioId);
        Assert.Equal("vendedor", usuario.NombreUsuario);
        Assert.Equal("V", usuario.Iniciales);
    }

    [Fact]
    public void El_usuario_del_evento_tiene_prioridad_sobre_el_token()
    {
        var contexto = new ContextoMensaje();

        var usuario = new UsuarioActualContextual(
            contexto,
            new UsuarioActualDesdeToken(CrearAccessor()),
            new UsuarioActualDesdeMensaje(contexto));

        Assert.Equal(1, usuario.UsuarioId);

        contexto.Establecer(
            CrearMensaje(2, "vendedor_principal"));

        Assert.Equal(2, usuario.UsuarioId);
        Assert.Equal("vendedor_principal", usuario.NombreUsuario);
        Assert.Equal("VP", usuario.Iniciales);
    }

    [Fact]
    public void La_identidad_del_evento_no_se_comparte_entre_scopes()
    {
        var servicios = new ServiceCollection();

        servicios.AddHttpContextAccessor();
        servicios.AddScoped<ContextoMensaje>();
        servicios.AddScoped<UsuarioActualDesdeToken>();
        servicios.AddScoped<UsuarioActualDesdeMensaje>();

        servicios.AddScoped<
            IUsuarioActual,
            UsuarioActualContextual>();

        using var proveedor = servicios.BuildServiceProvider(
            new ServiceProviderOptions
            {
                ValidateScopes = true
            });

        using var primero = proveedor.CreateScope();
        using var segundo = proveedor.CreateScope();

        var usuarioPrimero = primero.ServiceProvider
            .GetRequiredService<IUsuarioActual>();

        var usuarioSegundo = segundo.ServiceProvider
            .GetRequiredService<IUsuarioActual>();

        primero.ServiceProvider
            .GetRequiredService<ContextoMensaje>()
            .Establecer(CrearMensaje(1, "admin"));

        segundo.ServiceProvider
            .GetRequiredService<ContextoMensaje>()
            .Establecer(CrearMensaje(2, "vendedor"));

        Assert.Equal(1, usuarioPrimero.UsuarioId);
        Assert.Equal("admin", usuarioPrimero.NombreUsuario);

        Assert.Equal(2, usuarioSegundo.UsuarioId);
        Assert.Equal("vendedor", usuarioSegundo.NombreUsuario);

        Assert.NotSame(usuarioPrimero, usuarioSegundo);
    }
}
