using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Libreria.Client.Tests.Infraestructura;

namespace Libreria.Client.Tests.Pages;

public sealed class VentasSeguimientoTests
{
    [Theory]
    [InlineData("Pendiente", null)]
    [InlineData("Completada", null)]
    [InlineData("Rechazada", "Stock insuficiente.")]
    public async Task El_handler_devuelve_estado_y_motivo(string estado, string? motivo)
    {
        using var front = new FrontFactory();
        front.Gateway.Responder(HttpMethod.Get, "/api/ventas/7/estado", HttpStatusCode.OK,
            JsonSerializer.Serialize(new { id = 7, estado, motivo }));
        using var cliente = front.CrearCliente();
        var json = await cliente.GetFromJsonAsync<JsonElement>("/Ventas/Registrar?handler=Estado&id=7");
        Assert.Equal(7, json.GetProperty("id").GetInt32());
        Assert.Equal(estado, json.GetProperty("estado").GetString());
        Assert.Equal(motivo, json.GetProperty("motivo").GetString());
        Assert.Contains(front.Gateway.Recibidas, r => r.Metodo == "GET" && r.Ruta == "/api/ventas/7/estado");
    }

    [Theory]
    [InlineData(0, HttpStatusCode.BadRequest)]
    [InlineData(99, HttpStatusCode.NotFound)]
    public async Task El_handler_valida_la_venta(int id, HttpStatusCode esperado)
    {
        using var front = new FrontFactory();
        using var cliente = front.CrearCliente();
        using var respuesta = await cliente.GetAsync($"/Ventas/Registrar?handler=Estado&id={id}");
        Assert.Equal(esperado, respuesta.StatusCode);
        if (id == 0) Assert.DoesNotContain(front.Gateway.Recibidas, r => r.Ruta == "/api/ventas/0/estado");
    }

    [Fact]
    public async Task El_comprobante_entrega_los_bytes_sin_forzar_descarga()
    {
        using var front = new FrontFactory();
        // El gateway falso usa contenido de texto; estos bytes simulan la respuesta de Reportes.
        const string contenido = "%PDF-1.7\n%%EOF";
        front.Gateway.Responder(HttpMethod.Get, "/api/reportes/comprobante/7", HttpStatusCode.OK, contenido);
        using var cliente = front.CrearCliente();
        using var respuesta = await cliente.GetAsync("/Ventas/Comprobante/7");
        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.Equal("application/pdf", respuesta.Content.Headers.ContentType?.MediaType);
        Assert.NotEqual("attachment", respuesta.Content.Headers.ContentDisposition?.DispositionType);
        Assert.Equal(contenido, await respuesta.Content.ReadAsStringAsync());
        Assert.Contains(front.Gateway.Recibidas, r => r.Metodo == "GET" && r.Ruta == "/api/reportes/comprobante/7");
    }

    [Theory]
    [InlineData(HttpStatusCode.NotFound)]
    [InlineData(HttpStatusCode.Conflict)]
    public async Task El_comprobante_respeta_los_errores_del_servicio(HttpStatusCode estado)
    {
        using var front = new FrontFactory();
        front.Gateway.Responder(HttpMethod.Get, "/api/reportes/comprobante/7", estado,
            """{"title":"No se puede generar el comprobante."}""");
        using var cliente = front.CrearCliente();
        using var respuesta = await cliente.GetAsync("/Ventas/Comprobante/7");
        Assert.Equal(estado, respuesta.StatusCode);
    }
}
