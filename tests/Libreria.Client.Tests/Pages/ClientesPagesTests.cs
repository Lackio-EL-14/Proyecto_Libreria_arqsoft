using System.Net;
using Libreria.Client.Seguridad;
using Libreria.Client.Tests.Infraestructura;
using Microsoft.Extensions.DependencyInjection;

namespace Libreria.Client.Tests.Pages;

public sealed class ClientesPagesTests : IClassFixture<FrontFactory>
{
    private const string ClienteJson = """
        {"id":2,"ciNit":"4567890","razonSocial":"María Fernanda Quispe Choque","correo":"maria@correo.bo",
         "estado":true,"fechaCreacion":"2026-11-01T09:10:00","usuarioCreacionId":1,
         "fechaModificacion":null,"usuarioModificacionId":null}
        """;

    private readonly FrontFactory _front;

    public ClientesPagesTests(FrontFactory front)
    {
        _front = front;
        _front.Gateway.Responder(HttpMethod.Get, "/api/clientes", HttpStatusCode.OK, $"[{ClienteJson}]");
        _front.Gateway.Responder(HttpMethod.Get, "/api/clientes/2", HttpStatusCode.OK, ClienteJson);
        _front.Gateway.Responder(HttpMethod.Patch, "/api/clientes/2/estado", HttpStatusCode.NoContent, string.Empty);
        _front.Gateway.Responder(HttpMethod.Get, "/api/usuarios/nombres", HttpStatusCode.OK, """{"1":"Administrador"}""");
    }

    [Fact]
    public async Task Index_renders_protected_ids_and_default_modal_id_field()
    {
        var html = await _front.LeerPaginaAsync("/Clientes");

        Assert.DoesNotContain("name=\"publicId\"", html, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("name=\"id\"", html);
        Assert.DoesNotContain("href=\"/Clientes/Edit/2\"", html);
        Assert.Contains("/Clientes/Edit/", html);
    }

    [Fact]
    public async Task Edit_get_loads_page_when_protected_id_is_valid()
    {
        var protectedId = Protect("2");

        var html = await _front.LeerPaginaAsync($"/Clientes/Edit/{Uri.EscapeDataString(protectedId)}");

        Assert.Contains("María Fernanda Quispe Choque", html);
        Assert.Contains("4567890", html);
    }

    [Theory]
    [InlineData("2")]
    [InlineData("id-alterado")]
    public async Task Edit_get_returns_400_when_id_is_unprotected_or_tampered(string invalidId)
    {
        using var client = _front.CrearCliente();

        var response = await client.GetAsync($"/Clientes/Edit/{invalidId}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Status_post_succeeds_with_protected_id()
    {
        var protectedId = Protect("2");

        var (response, _) = await _front.EnviarFormularioAsync(
            _front.CrearCliente(),
            "/Clientes",
            new Dictionary<string, string> { ["id"] = protectedId },
            handler: "DarDeBaja");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
    }

    [Theory]
    [InlineData("")]
    [InlineData("2")]
    [InlineData("tampered-token")]
    public async Task Status_post_returns_400_when_id_is_invalid(string invalidId)
    {
        var (response, _) = await _front.EnviarFormularioAsync(
            _front.CrearCliente(),
            "/Clientes",
            new Dictionary<string, string> { ["id"] = invalidId },
            handler: "DarDeBaja");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private string Protect(string id)
    {
        using var scope = _front.Services.CreateScope();
        return scope.ServiceProvider.GetRequiredService<IUrlProtector>().Cifrar(id);
    }
}
