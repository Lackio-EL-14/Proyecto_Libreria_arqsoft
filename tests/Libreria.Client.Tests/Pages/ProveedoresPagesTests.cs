using System.Net;
using Libreria.Client.Seguridad;
using Libreria.Client.Tests.Infraestructura;
using Microsoft.Extensions.DependencyInjection;

namespace Libreria.Client.Tests.Pages;

public sealed class ProveedoresPagesTests : IClassFixture<FrontFactory>
{
    private const string ProveedorJson = """
        {"id":1,"nit":"1020304050","razonSocial":"Distribuidora Escolar Andina","telefono":"33600001",
         "correo":"contacto@andina.bo","estado":true,"nombreContacto":"Ana Pérez","cargoContacto":"Ejecutiva comercial",
         "telefonoContacto":"70010001","correoContacto":"ana.perez@andina.bo","fechaCreacion":"2026-11-01T09:00:00",
         "usuarioCreacionId":1,"fechaModificacion":null,"usuarioModificacionId":null}
        """;

    private readonly FrontFactory _front;

    public ProveedoresPagesTests(FrontFactory front)
    {
        _front = front;
        _front.Gateway.Responder(HttpMethod.Get, "/api/proveedores", HttpStatusCode.OK, $"[{ProveedorJson}]");
        _front.Gateway.Responder(HttpMethod.Get, "/api/proveedores/1", HttpStatusCode.OK, ProveedorJson);
        _front.Gateway.Responder(HttpMethod.Patch, "/api/proveedores/1/estado", HttpStatusCode.NoContent, string.Empty);
        _front.Gateway.Responder(HttpMethod.Get, "/api/usuarios/nombres", HttpStatusCode.OK, """{"1":"Administrador"}""");
    }

    [Fact]
    public async Task Index_renders_protected_ids_and_default_modal_id_field()
    {
        var html = await _front.LeerPaginaAsync("/Proveedores");

        Assert.DoesNotContain("name=\"publicId\"", html, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("name=\"id\"", html);
        Assert.DoesNotContain("href=\"/Proveedores/Edit/1\"", html);
        Assert.Contains("/Proveedores/Edit/", html);
    }

    [Fact]
    public async Task Edit_get_loads_page_when_protected_id_is_valid()
    {
        var protectedId = Protect("1");

        var html = await _front.LeerPaginaAsync($"/Proveedores/Edit/{Uri.EscapeDataString(protectedId)}");

        Assert.Contains("Distribuidora Escolar Andina", html);
        Assert.Contains("Ejecutiva comercial", html);
    }

    [Theory]
    [InlineData("1")]
    [InlineData("id-alterado")]
    public async Task Edit_get_returns_400_when_id_is_unprotected_or_tampered(string invalidId)
    {
        using var client = _front.CrearCliente();

        var response = await client.GetAsync($"/Proveedores/Edit/{invalidId}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Status_post_succeeds_with_protected_id()
    {
        var protectedId = Protect("1");

        var (response, _) = await _front.EnviarFormularioAsync(
            _front.CrearCliente(),
            "/Proveedores",
            new Dictionary<string, string> { ["id"] = protectedId },
            handler: "DarDeBaja");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
    }

    [Theory]
    [InlineData("")]
    [InlineData("1")]
    [InlineData("tampered-token")]
    public async Task Status_post_returns_400_when_id_is_invalid(string invalidId)
    {
        var (response, _) = await _front.EnviarFormularioAsync(
            _front.CrearCliente(),
            "/Proveedores",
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
