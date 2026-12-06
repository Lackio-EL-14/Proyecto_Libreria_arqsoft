using System.Net;
using System.Security.Claims;
using System.Text.Json;
using Libreria.Client.Adapters.Usuarios;
using Libreria.Client.Adapters.Ventas;
using Libreria.Client.DTOs.Usuarios;
using Libreria.Client.DTOs.Ventas;
using Libreria.Client.Pages.Ventas;
using Libreria.Client.Seguridad;
using Libreria.Client.Tests.Infraestructura;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.DependencyInjection;

namespace Libreria.Client.Tests.Pages;

public sealed class VentasIndexPagesTests : IClassFixture<FrontFactory>
{
    private const string VentasListadoJson = """
        [
          {"id":1,"fechaCreacion":"2026-11-25T14:00:00Z","clienteId":1,"clienteCiNit":"9999999",
           "clienteRazonSocial":"Universidad Mayor","total":390.00,"estado":"Completada","vendedorIniciales":"V"},
          {"id":4,"fechaCreacion":"2026-11-28T15:00:00Z","clienteId":2,"clienteCiNit":"4567890",
           "clienteRazonSocial":"María Fernanda Quispe Choque","total":120.00,"estado":"Pendiente","vendedorIniciales":"A"}
        ]
        """;

    private const string VentaDetalleJson = """
        {
          "id":1,"fechaCreacion":"2026-11-25T14:00:00Z","clienteId":1,"clienteCiNit":"9999999",
          "clienteRazonSocial":"Universidad Mayor","total":390.00,"estado":"Completada","vendedorIniciales":"V",
          "motivoRechazo":null,"fechaAnulacion":null,"motivoAnulacion":null,"usuarioAnulacionId":null,
          "usuarioCreacionId":2,"fechaModificacion":null,"usuarioModificacionId":null,"ganancia":90.00,
          "lineas":[
            {"id":1,"productoId":"6750d0000000000000000001","productoNombre":"Cuaderno Universitario",
             "cantidad":10,"precioUnitario":39.00,"importe":390.00,"ganancia":90.00}
          ],
          "historial":[
            {"estadoAnterior":null,"estadoNuevo":"Pendiente","motivo":null,"usuarioId":2,"fecha":"2026-11-25T14:00:00Z"},
            {"estadoAnterior":"Pendiente","estadoNuevo":"Completada","motivo":null,"usuarioId":2,"fecha":"2026-11-25T14:00:02Z"}
          ]
        }
        """;

    private const string EstadoVentaJson = """{"id":4,"estado":"Completada","motivo":null}""";

    private readonly FrontFactory _front;

    public VentasIndexPagesTests(FrontFactory front)
    {
        _front = front;
        _front.Gateway.Responder(HttpMethod.Get, "/api/ventas", HttpStatusCode.OK, VentasListadoJson);
        _front.Gateway.Responder(HttpMethod.Get, "/api/ventas/1", HttpStatusCode.OK, VentaDetalleJson);
        _front.Gateway.Responder(HttpMethod.Get, "/api/ventas/4/estado", HttpStatusCode.OK, EstadoVentaJson);
        _front.Gateway.Responder(HttpMethod.Get, "/api/usuarios/nombres", HttpStatusCode.OK,
            """{"1":"Administrador Sistema","2":"Vendedor Mostrador"}""");
    }

    [Fact]
    public async Task Index_renders_sales_with_badges_protected_ids_and_clean_spanish_text()
    {
        var html = await _front.LeerPaginaAsync("/Ventas");

        Assert.Contains("Ventas registradas", html);
        Assert.Contains("Universidad Mayor", html);
        Assert.Contains("Completada", html);
        Assert.Contains("Pendiente", html);
        Assert.Contains("badge--accent", html);
        Assert.Contains("badge--warning", html);
        Assert.DoesNotContain("data-venta-id=\"1\"", html);
        Assert.Contains("data-hay-en-proceso=\"true\"", html);
        TextosVisibles.SinNombresInternosNiIngles(html);
    }

    [Fact]
    public async Task Index_shows_validation_error_when_date_range_is_inverted()
    {
        _front.Gateway.Recibidas.Clear();

        var html = await _front.LeerPaginaAsync("/Ventas?desde=2026-11-30&hasta=2026-11-01");

        Assert.Contains("La fecha hasta no puede ser anterior a la fecha desde.", html);
        Assert.DoesNotContain(_front.Gateway.Recibidas, request => request.Ruta == "/api/ventas");
    }

    [Fact]
    public async Task Detail_handler_returns_enriched_json_with_resolved_users_and_profit_for_admin()
    {
        using var client = _front.CrearCliente();
        var protectedId = Protect("1");

        var response = await client.GetAsync($"/Ventas?handler=Detalle&id={Uri.EscapeDataString(protectedId)}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = json.RootElement;
        Assert.Equal(1, root.GetProperty("id").GetInt32());
        Assert.Equal("Universidad Mayor", root.GetProperty("clienteRazonSocial").GetString());
        Assert.Equal("Vendedor Mostrador", root.GetProperty("creadoPor").GetString());
        Assert.True(root.GetProperty("esAdministrador").GetBoolean());
        Assert.Equal(90.00m, root.GetProperty("ganancia").GetDecimal());
        Assert.Equal("Vendedor Mostrador", root.GetProperty("historial")[0].GetProperty("usuario").GetString());
        Assert.Equal("Inicio → Pendiente", root.GetProperty("historial")[0].GetProperty("transicion").GetString());
    }

    [Theory]
    [InlineData("1")]
    [InlineData("token-alterado")]
    [InlineData("")]
    public async Task Detail_and_state_handlers_return_400_for_unprotected_or_tampered_id(string invalidId)
    {
        using var client = _front.CrearCliente();

        var detailResponse = await client.GetAsync($"/Ventas?handler=Detalle&id={Uri.EscapeDataString(invalidId)}");
        var stateResponse = await client.GetAsync($"/Ventas?handler=Estado&id={Uri.EscapeDataString(invalidId)}");

        Assert.Equal(HttpStatusCode.BadRequest, detailResponse.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, stateResponse.StatusCode);
    }

    [Fact]
    public async Task Detail_handler_returns_404_when_sale_does_not_exist()
    {
        using var client = _front.CrearCliente();
        var protectedId = Protect("999");

        var response = await client.GetAsync($"/Ventas?handler=Detalle&id={Uri.EscapeDataString(protectedId)}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task State_handler_calls_estado_endpoint_and_returns_status_json()
    {
        using var client = _front.CrearCliente();
        var protectedId = Protect("4");

        var response = await client.GetAsync($"/Ventas?handler=Estado&id={Uri.EscapeDataString(protectedId)}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = json.RootElement;
        Assert.Equal(4, root.GetProperty("id").GetInt32());
        Assert.Equal("Completada", root.GetProperty("estado").GetString());
        Assert.True(root.GetProperty("esFinal").GetBoolean());
        Assert.Contains(_front.Gateway.Recibidas, r => r.Ruta == "/api/ventas/4/estado");
    }

    [Fact]
    public async Task Detail_handler_hides_profit_when_user_is_vendedor()
    {
        var protector = new PassThroughProtector();
        var detail = new VentaDetalleDto(
            1, DateTime.UtcNow, 1, "9999999", "Universidad Mayor", 390m, EstadosVenta.Completada, "V",
            null, null, null, null, 2, null, null, 90m,
            [new DetalleVentaDto(1, "6750d0000000000000000001", "Cuaderno", 10, 39m, 390m, 90m)],
            [new HistorialEstadoVentaDto(null, EstadosVenta.Pendiente, null, 2, DateTime.UtcNow)]);
        var model = new IndexModel(new FakeVentasApi(detail), new FakeUsuariosApi(), protector)
        {
            PageContext = CreatePageContextWithRole(RolesSistema.Vendedor)
        };

        var result = Assert.IsType<JsonResult>(await model.OnGetDetalleAsync("1", CancellationToken.None));
        using var json = JsonDocument.Parse(JsonSerializer.Serialize(result.Value));
        var root = json.RootElement;

        Assert.False(root.GetProperty("esAdministrador").GetBoolean());
        Assert.Equal(JsonValueKind.Null, root.GetProperty("ganancia").ValueKind);
        Assert.Equal(JsonValueKind.Null, root.GetProperty("lineas")[0].GetProperty("ganancia").ValueKind);
    }

    private string Protect(string id)
    {
        using var scope = _front.Services.CreateScope();
        return scope.ServiceProvider.GetRequiredService<IUrlProtector>().Cifrar(id);
    }

    private static PageContext CreatePageContextWithRole(string role)
    {
        var identity = new ClaimsIdentity([new Claim(ClaimsKeycloak.Roles, role)], "Test", "name", ClaimsKeycloak.Roles);
        return new PageContext { HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(identity) } };
    }

    private sealed class PassThroughProtector : IUrlProtector
    {
        public string Cifrar(string id) => id;
        public string? Descifrar(string textoCifrado) => textoCifrado;
    }

    private sealed class FakeVentasApi(VentaDetalleDto detail) : IVentasApi
    {
        public Task<(DTOs.Common.ResultadoApi Resultado, VentaRegistradaDto? Venta)> RegistrarVentaAsync(
            RegistrarVentaInput input, CancellationToken ct = default) => throw new NotSupportedException();

        public Task<EstadoVentaDto?> ObtenerEstadoAsync(int id, CancellationToken ct = default) =>
            Task.FromResult<EstadoVentaDto?>(new EstadoVentaDto(id, detail.Estado, null));

        public Task<IReadOnlyList<VentaResumenDto>> ObtenerVentasAsync(FiltroVentas filtro, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<VentaResumenDto>>([]);

        public Task<VentaDetalleDto?> ObtenerVentaAsync(int id, CancellationToken ct = default) =>
            Task.FromResult<VentaDetalleDto?>(detail);

        public Task<DTOs.Common.ResultadoApi> AnularVentaAsync(int id, AnularVentaInput input, CancellationToken ct = default) =>
            throw new NotSupportedException();
    }

    private sealed class FakeUsuariosApi : IUsuariosApi
    {
        public Task<IReadOnlyList<UserListItemDto>> ObtenerUsuariosAsync(
            string? estado = null, string? orden = null, bool descendente = false, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<string>> ObtenerRolesAsync(CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<CreateUserResultDto?> CrearUsuarioAsync(CreateUserRequestDto request, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task DarDeBajaUsuarioAsync(int usuarioId, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task CambiarContrasenaAsync(ChangePasswordRequestDto request, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<bool> SesionActivaAsync(int usuarioId, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyDictionary<int, string>> ObtenerNombresAsync(
            IEnumerable<int> usuarioIds, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyDictionary<int, string>>(new Dictionary<int, string> { [2] = "Vendedor Mostrador" });

        public Task<IReadOnlyDictionary<Guid, string>> ObtenerNombresPorSubAsync(
            IEnumerable<Guid> keycloakIds, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }
}
