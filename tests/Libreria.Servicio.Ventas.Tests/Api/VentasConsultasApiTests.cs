using System.Net;
using System.Net.Http.Json;
using Libreria.Servicio.Ventas.Application.Models.Ventas;
using Libreria.Servicio.Ventas.Tests.Seguridad;

namespace Libreria.Servicio.Ventas.Tests.Api;

public sealed class VentasConsultasApiTests : IDisposable
{
    private readonly VentasApiFactory _fabrica = new();
    private readonly HttpClient _http;

    public VentasConsultasApiTests()
    {
        _http = _fabrica.CreateClient();
    }

    public void Dispose()
    {
        _http.Dispose();
        _fabrica.Dispose();
    }

    [Fact]
    public async Task Listado_sin_token_responde_401()
    {
        using var respuesta = await _http.GetAsync("api/ventas");

        Assert.Equal(HttpStatusCode.Unauthorized, respuesta.StatusCode);
    }

    [Fact]
    public async Task Listado_filtra_y_ordena_para_vendedor()
    {
        using var respuesta = await EnviarAsync(
            "api/ventas?desde=2026-12-01&hasta=2026-12-01&estado=Completada&orden=Cliente&descendente=false",
            TokensDePrueba.Vendedor());

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        var ventas = await respuesta.Content.ReadFromJsonAsync<VentaResumen[]>();
        Assert.Equal(1, Assert.Single(ventas!).Id);
    }

    [Fact]
    public async Task Detalle_solo_muestra_ganancia_al_administrador()
    {
        using var respuestaVendedor = await EnviarAsync("api/ventas/1", TokensDePrueba.Vendedor());
        using var respuestaAdmin = await EnviarAsync("api/ventas/1", TokensDePrueba.Admin());

        Assert.Equal(HttpStatusCode.OK, respuestaVendedor.StatusCode);
        Assert.Equal(HttpStatusCode.OK, respuestaAdmin.StatusCode);
        Assert.Null((await respuestaVendedor.Content.ReadFromJsonAsync<VentaDetalle>())!.Ganancia);
        Assert.Equal(5m, (await respuestaAdmin.Content.ReadFromJsonAsync<VentaDetalle>())!.Ganancia);
    }

    [Fact]
    public async Task Filtro_invalido_responde_400_con_ProblemDetails()
    {
        using var respuesta = await EnviarAsync(
            "api/ventas?desde=2026-12-02&hasta=2026-12-01&estado=NoExiste",
            TokensDePrueba.Admin());

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        Assert.Equal("application/problem+json", respuesta.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Comprobante_devuelve_iniciales_y_estado_invalido_responde_409()
    {
        using var completada = await EnviarAsync(
            "api/ventas/1/comprobante-datos",
            TokensDePrueba.Vendedor());
        using var pendiente = await EnviarAsync(
            "api/ventas/2/comprobante-datos",
            TokensDePrueba.Vendedor());

        Assert.Equal(HttpStatusCode.OK, completada.StatusCode);
        Assert.Equal("AP", (await completada.Content.ReadFromJsonAsync<ComprobanteVenta>())!.VendedorIniciales);
        Assert.Equal(HttpStatusCode.Conflict, pendiente.StatusCode);
    }

    private Task<HttpResponseMessage> EnviarAsync(string ruta, string token)
    {
        var solicitud = new HttpRequestMessage(HttpMethod.Get, ruta);
        solicitud.Headers.Authorization = TokensDePrueba.Bearer(token);
        return _http.SendAsync(solicitud);
    }
}
