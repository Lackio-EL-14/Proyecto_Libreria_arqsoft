using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Libreria.Client.DTOs.Ventas;
using Libreria.Client.Tests.Infraestructura;

namespace Libreria.Client.Tests.Pages;

public sealed class VentasRegistrarTests
{
    private const string ProductoId = "6750d0000000000000000001";
    private const string ClientesJson = """
        [{"id":2,"ciNit":"12345","razonSocial":"Cliente de prueba","estado":true,
          "fechaCreacion":"2026-12-02T10:00:00","usuarioCreacionId":1}]
        """;

    [Fact]
    public async Task La_pantalla_reutiliza_los_dos_modales_y_los_buscadores()
    {
        using var front = new FrontFactory();
        var html = await front.LeerPaginaAsync("/Ventas/Registrar");
        Assert.Contains("buscar-cliente", html);
        Assert.Contains("buscar-producto", html);
        Assert.Contains("cliente-alta-modal", html);
        Assert.Contains("venta-confirmacion-modal", html);
        Assert.Contains("venta-registrar.js", html);
        Assert.Contains("handler=Estado", html);
        Assert.Contains("__RequestVerificationToken", html);
    }

    [Fact]
    public async Task Los_buscadores_devuelven_ids_puros()
    {
        using var front = new FrontFactory();
        front.Gateway.Responder(HttpMethod.Get, "/api/clientes", HttpStatusCode.OK, ClientesJson);
        front.Gateway.Responder(HttpMethod.Get, "/api/productos/buscar", HttpStatusCode.OK,
            """[{"id":"6750d0000000000000000001","nombre":"Cuaderno","precioVenta":15.50,"stock":20}]""");
        using var cliente = front.CrearCliente();
        var clientes = await cliente.GetFromJsonAsync<JsonElement>("/Ventas/Registrar?handler=BuscarClientes&ciNit=12345");
        var productos = await cliente.GetFromJsonAsync<JsonElement>("/Ventas/Registrar?handler=BuscarProductos&nombre=Cuaderno");
        Assert.Equal(2, clientes[0].GetProperty("id").GetInt32());
        Assert.Equal(ProductoId, productos[0].GetProperty("id").GetString());
        Assert.Equal(20, productos[0].GetProperty("stock").GetInt32());
    }

    [Fact]
    public async Task El_alta_rapida_selecciona_el_cliente_registrado()
    {
        using var front = new FrontFactory();
        front.Gateway.Responder(HttpMethod.Post, "/api/clientes", HttpStatusCode.Created, "{}");
        front.Gateway.Responder(HttpMethod.Get, "/api/clientes", HttpStatusCode.OK, ClientesJson);
        using var cliente = front.CrearCliente();
        var (respuesta, _) = await front.EnviarFormularioAsync(cliente, "/Ventas/Registrar",
            new Dictionary<string, string> { ["Input.CiNit"] = "12345", ["Input.RazonSocial"] = "Cliente de prueba" },
            "CrearCliente");
        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        var json = await respuesta.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(json.GetProperty("exitoso").GetBoolean());
        Assert.Equal(2, json.GetProperty("cliente").GetProperty("id").GetInt32());
        Assert.Contains(front.Gateway.Recibidas, r => r.Metodo == "POST" && r.Ruta == "/api/clientes");
    }

    [Fact]
    public async Task Guardar_envia_ids_y_cantidad_y_conserva_el_estado_pendiente()
    {
        using var front = new FrontFactory();
        front.Gateway.Responder(HttpMethod.Post, "/api/ventas", HttpStatusCode.Accepted,
            """{"id":7,"estado":"Pendiente"}""");
        using var cliente = front.CrearCliente();
        var solicitud = Guid.NewGuid();
        using var respuesta = await EnviarVentaAsync(cliente,
            new RegistrarVentaInput(solicitud, 2, [new LineaVentaInput(ProductoId, 3)]));
        Assert.Equal(HttpStatusCode.Accepted, respuesta.StatusCode);
        var json = await respuesta.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(7, json.GetProperty("venta").GetProperty("id").GetInt32());
        Assert.Equal("Pendiente", json.GetProperty("venta").GetProperty("estado").GetString());
        Assert.Equal("/Ventas/Comprobante/7", json.GetProperty("urlComprobante").GetString());
        var peticion = Assert.Single(front.Gateway.Recibidas, r => r.Metodo == "POST" && r.Ruta == "/api/ventas");
        using var cuerpo = JsonDocument.Parse(peticion.Cuerpo);
        Assert.Equal(solicitud, cuerpo.RootElement.GetProperty("solicitudId").GetGuid());
        Assert.Equal(2, cuerpo.RootElement.GetProperty("clienteId").GetInt32());
        Assert.Equal(ProductoId, cuerpo.RootElement.GetProperty("lineas")[0].GetProperty("productoId").GetString());
        Assert.Equal(3, cuerpo.RootElement.GetProperty("lineas")[0].GetProperty("cantidad").GetInt32());
        Assert.False(cuerpo.RootElement.TryGetProperty("total", out _));
    }

    [Theory]
    [InlineData(0, ProductoId, 1)]
    [InlineData(2, "invalido", 1)]
    [InlineData(2, ProductoId, 0)]
    public async Task Una_venta_invalida_no_llega_al_servicio(int clienteId, string productoId, int cantidad)
    {
        using var front = new FrontFactory();
        using var cliente = front.CrearCliente();
        using var respuesta = await EnviarVentaAsync(cliente,
            new RegistrarVentaInput(Guid.NewGuid(), clienteId, [new LineaVentaInput(productoId, cantidad)]));
        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        Assert.DoesNotContain(front.Gateway.Recibidas, r => r.Metodo == "POST" && r.Ruta == "/api/ventas");
    }

    private static async Task<HttpResponseMessage> EnviarVentaAsync(HttpClient cliente, RegistrarVentaInput venta)
    {
        var html = await cliente.GetStringAsync("/Ventas/Registrar");
        using var peticion = new HttpRequestMessage(HttpMethod.Post, "/Ventas/Registrar?handler=GuardarVenta")
        {
            Content = JsonContent.Create(venta)
        };
        peticion.Headers.Add("RequestVerificationToken", FrontFactory.TokenAntiforgery(html));
        return await cliente.SendAsync(peticion);
    }
}
