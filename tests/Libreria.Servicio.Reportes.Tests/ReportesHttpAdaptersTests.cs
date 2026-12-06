using System.Net;
using System.Text;
using Libreria.Servicio.Reportes.Domain;
using Libreria.Servicio.Reportes.Infrastructure.Http;
using Microsoft.AspNetCore.Http;

namespace Libreria.Servicio.Reportes.Tests;

public sealed class ReportesHttpAdaptersTests
{
    [Fact]
    public async Task Ventas_adapter_reenvia_el_bearer_y_consulta_por_la_ruta_contrato()
    {
        var httpContext = new HttpContextAccessor { HttpContext = new DefaultHttpContext() };
        httpContext.HttpContext.Request.Headers.Authorization = "Bearer token-de-prueba";
        var handler = new CapturarSolicitudHandler(_ => Responder(HttpStatusCode.OK, "[]"));
        using var http = new HttpClient(new ReenviarAutorizacionHandler(httpContext) { InnerHandler = handler })
        {
            BaseAddress = new Uri("http://ventas/")
        };
        var adapter = new VentasReportesHttpAdapter(http);

        var resultado = await adapter.ListarAsync(new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 30), default);

        Assert.True(resultado.IsSuccess);
        Assert.Equal("Bearer token-de-prueba", handler.Autorizacion);
        Assert.Equal("/api/ventas?orden=Fecha&descendente=true&desde=2026-11-01&hasta=2026-11-30", handler.Ruta);
    }

    [Fact]
    public async Task Ventas_caidas_producen_resultado_503_en_espanol()
    {
        using var http = new HttpClient(new CapturarSolicitudHandler(_ => Responder(HttpStatusCode.ServiceUnavailable, "")))
        {
            BaseAddress = new Uri("http://ventas/")
        };
        var adapter = new VentasReportesHttpAdapter(http);

        var resultado = await adapter.ListarAsync(null, null, default);

        Assert.Equal(TipoError.NoDisponible, resultado.Tipo);
        Assert.Contains("no está disponible", resultado.Errors()[0]);
    }

    private static HttpResponseMessage Responder(HttpStatusCode estado, string cuerpo) => new(estado)
    {
        Content = new StringContent(cuerpo, Encoding.UTF8, "application/json")
    };

    private sealed class CapturarSolicitudHandler(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
    {
        public string? Autorizacion { get; private set; }
        public string? Ruta { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Autorizacion = request.Headers.Authorization?.ToString();
            Ruta = request.RequestUri?.PathAndQuery;
            return Task.FromResult(responder(request));
        }
    }
}
