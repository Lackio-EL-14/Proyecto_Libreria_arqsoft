using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Libreria.Servicio.Ventas.Application.Models.Mensajeria.Eventos;
using Libreria.Servicio.Ventas.Application.Models.Ventas;
using Libreria.Servicio.Ventas.Tests.Fakes;
using Libreria.Servicio.Ventas.Tests.Seguridad;
using Microsoft.Extensions.DependencyInjection;

namespace Libreria.Servicio.Ventas.Tests.Api;

public sealed class RegistrarVentaApiTests
{
    [Fact]
    public async Task Vendedor_inicia_saga_consulta_estado_y_recibe_202()
    {
        using var fabrica = new VentasApiFactory();
        using var http = fabrica.CreateClient();
        var input = Input();

        using var respuesta = await RegistrarAsync(http, input, TokensDePrueba.Vendedor());

        Assert.Equal(HttpStatusCode.Accepted, respuesta.StatusCode);
        var creada = await respuesta.Content.ReadFromJsonAsync<VentaRegistroIniciado>();
        Assert.Equal("Pendiente", creada!.Estado);

        using var estado = new HttpRequestMessage(HttpMethod.Get, $"api/ventas/{creada.Id}/estado");
        estado.Headers.Authorization = TokensDePrueba.Bearer(TokensDePrueba.Vendedor());
        using var respuestaEstado = await http.SendAsync(estado);
        Assert.Equal(HttpStatusCode.OK, respuestaEstado.StatusCode);
        Assert.Equal(
            new VentaEstado(creada.Id, "Pendiente", null),
            await respuestaEstado.Content.ReadFromJsonAsync<VentaEstado>());

        var salida = Assert.Single(fabrica.Services.GetRequiredService<OutboxEnMemoria>().Mensajes);
        var evento = JsonSerializer.Deserialize<VentaRegistrada>(
            salida.ContenidoJson,
            new JsonSerializerOptions(JsonSerializerDefaults.Web));
        Assert.Equal(TokensDePrueba.UsuarioIdVendedor, evento!.UsuarioId);
        Assert.Equal("vendedor", evento.NombreUsuario);
    }

    [Fact]
    public async Task Doble_envio_con_solicitud_id_igual_devuelve_misma_venta()
    {
        using var fabrica = new VentasApiFactory();
        using var http = fabrica.CreateClient();
        var input = Input();

        using var primeraRespuesta = await RegistrarAsync(http, input, TokensDePrueba.Admin());
        using var segundaRespuesta = await RegistrarAsync(http, input, TokensDePrueba.Admin());
        var primera = await primeraRespuesta.Content.ReadFromJsonAsync<VentaRegistroIniciado>();
        var segunda = await segundaRespuesta.Content.ReadFromJsonAsync<VentaRegistroIniciado>();

        Assert.Equal(HttpStatusCode.Accepted, primeraRespuesta.StatusCode);
        Assert.Equal(HttpStatusCode.Accepted, segundaRespuesta.StatusCode);
        Assert.Equal(primera, segunda);
        Assert.Single(fabrica.Services.GetRequiredService<OutboxEnMemoria>().Mensajes);
    }

    [Fact]
    public async Task Venta_sin_lineas_responde_400()
    {
        using var fabrica = new VentasApiFactory();
        using var http = fabrica.CreateClient();

        using var respuesta = await RegistrarAsync(
            http,
            new RegistrarVentaInput(Guid.NewGuid(), 1, []),
            TokensDePrueba.Admin());

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        Assert.Empty(fabrica.Services.GetRequiredService<OutboxEnMemoria>().Mensajes);
    }

    private static RegistrarVentaInput Input() => new(
        Guid.NewGuid(),
        1,
        [new LineaVentaInput(ProductosPortFalso.ProductoId, 2)]);

    private static Task<HttpResponseMessage> RegistrarAsync(
        HttpClient http,
        RegistrarVentaInput input,
        string token)
    {
        var solicitud = new HttpRequestMessage(HttpMethod.Post, "api/ventas")
        {
            Content = JsonContent.Create(input)
        };
        solicitud.Headers.Authorization = TokensDePrueba.Bearer(token);
        return http.SendAsync(solicitud);
    }
}
