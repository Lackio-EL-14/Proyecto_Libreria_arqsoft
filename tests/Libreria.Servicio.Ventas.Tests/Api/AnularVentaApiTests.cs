using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Libreria.Servicio.Ventas.Application.Models.Mensajeria.Eventos;
using Libreria.Servicio.Ventas.Application.Models.Ventas;
using Libreria.Servicio.Ventas.Tests.Fakes;
using Libreria.Servicio.Ventas.Tests.Seguridad;
using Microsoft.Extensions.DependencyInjection;

namespace Libreria.Servicio.Ventas.Tests.Api;

public sealed class AnularVentaApiTests
{
    [Fact]
    public async Task Administrador_inicia_saga_y_recibe_202()
    {
        using var fabrica = new VentasApiFactory();
        using var http = fabrica.CreateClient();

        using var respuesta = await AnularAsync(
            http,
            1,
            "Pedido duplicado por error del cliente.",
            TokensDePrueba.Admin());

        Assert.Equal(HttpStatusCode.Accepted, respuesta.StatusCode);
        var contenido = await respuesta.Content.ReadFromJsonAsync<VentaAnulacionIniciada>();
        Assert.Equal(new VentaAnulacionIniciada(1, "Anulando"), contenido);

        var salida = Assert.Single(fabrica.Services.GetRequiredService<OutboxEnMemoria>().Mensajes);
        Assert.Equal(RoutingKeysSaga.VentaAnulacionSolicitada, salida.RoutingKey);
        var evento = JsonSerializer.Deserialize<VentaAnulacionSolicitada>(
            salida.ContenidoJson,
            new JsonSerializerOptions(JsonSerializerDefaults.Web));
        Assert.Equal(1, evento!.VentaId);
        Assert.Equal(TokensDePrueba.UsuarioIdAdmin, evento.UsuarioId);
        Assert.Equal("admin", evento.NombreUsuario);
        Assert.Single(evento.Lineas);
    }

    [Fact]
    public async Task Vendedor_no_puede_anular_y_recibe_403()
    {
        using var fabrica = new VentasApiFactory();
        using var http = fabrica.CreateClient();

        using var respuesta = await AnularAsync(
            http,
            1,
            "Pedido duplicado por error del cliente.",
            TokensDePrueba.Vendedor());

        Assert.Equal(HttpStatusCode.Forbidden, respuesta.StatusCode);
        Assert.Empty(fabrica.Services.GetRequiredService<OutboxEnMemoria>().Mensajes);
    }

    [Fact]
    public async Task Motivo_invalido_responde_400_sin_modificar_ni_publicar()
    {
        using var fabrica = new VentasApiFactory();
        using var http = fabrica.CreateClient();

        using var respuesta = await AnularAsync(http, 1, "corto", TokensDePrueba.Admin());

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        Assert.Equal("application/problem+json", respuesta.Content.Headers.ContentType?.MediaType);
        Assert.Empty(fabrica.Services.GetRequiredService<OutboxEnMemoria>().Mensajes);
    }

    [Fact]
    public async Task Venta_pendiente_no_se_puede_anular_y_responde_409()
    {
        using var fabrica = new VentasApiFactory();
        using var http = fabrica.CreateClient();

        using var respuesta = await AnularAsync(
            http,
            2,
            "Pedido duplicado por error del cliente.",
            TokensDePrueba.Admin());

        Assert.Equal(HttpStatusCode.Conflict, respuesta.StatusCode);
        Assert.Empty(fabrica.Services.GetRequiredService<OutboxEnMemoria>().Mensajes);
    }

    [Fact]
    public async Task Segunda_anulacion_responde_409_y_no_duplica_el_outbox()
    {
        using var fabrica = new VentasApiFactory();
        using var http = fabrica.CreateClient();

        using var primera = await AnularAsync(
            http,
            1,
            "Pedido duplicado por error del cliente.",
            TokensDePrueba.Admin());
        using var segunda = await AnularAsync(
            http,
            1,
            "Segundo intento de anulación.",
            TokensDePrueba.Admin());

        Assert.Equal(HttpStatusCode.Accepted, primera.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, segunda.StatusCode);
        Assert.Single(fabrica.Services.GetRequiredService<OutboxEnMemoria>().Mensajes);
    }

    [Fact]
    public async Task Venta_inexistente_responde_404()
    {
        using var fabrica = new VentasApiFactory();
        using var http = fabrica.CreateClient();

        using var respuesta = await AnularAsync(
            http,
            999,
            "Pedido duplicado por error del cliente.",
            TokensDePrueba.Admin());

        Assert.Equal(HttpStatusCode.NotFound, respuesta.StatusCode);
    }

    private static Task<HttpResponseMessage> AnularAsync(
        HttpClient http,
        int ventaId,
        string motivo,
        string token)
    {
        var solicitud = new HttpRequestMessage(HttpMethod.Post, $"api/ventas/{ventaId}/anular")
        {
            Content = JsonContent.Create(new AnularVentaInput(motivo))
        };
        solicitud.Headers.Authorization = TokensDePrueba.Bearer(token);
        return http.SendAsync(solicitud);
    }
}
