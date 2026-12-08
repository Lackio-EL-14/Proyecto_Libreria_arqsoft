using System.Net;
using System.Net.Http.Headers;
using System.Text;
using Libreria.Servicio.Ventas.Infrastructure.Http;
using Microsoft.AspNetCore.Http;

namespace Libreria.Servicio.Ventas.Tests.Infrastructure;

public sealed class DependenciasVentaHttpAdaptersTests
{
    [Fact]
    public async Task Reenviar_autorizacion_propaga_el_bearer_recibido()
    {
        var contexto = new DefaultHttpContext();
        contexto.Request.Headers.Authorization = "Bearer token-de-prueba";
        var destino = new CapturarSolicitudHandler(_ => RespuestaJson("{}"));
        var handler = new ReenviarAutorizacionHandler(new HttpContextAccessor
        {
            HttpContext = contexto
        })
        {
            InnerHandler = destino
        };
        using var http = new HttpClient(handler) { BaseAddress = new Uri("http://dependencia/") };

        using var respuesta = await http.GetAsync("api/recurso");

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.Equal(
            new AuthenticationHeaderValue("Bearer", "token-de-prueba"),
            destino.UltimaSolicitud!.Headers.Authorization);
    }

    [Fact]
    public async Task Adaptadores_consumen_los_contratos_reales_de_clientes_y_productos()
    {
        var clienteHandler = new CapturarSolicitudHandler(_ => RespuestaJson(
            """{"id":1,"ciNit":"9999999","razonSocial":"Universidad Mayor","estado":true,"correo":null}"""));
        using var clienteHttp = new HttpClient(clienteHandler) { BaseAddress = new Uri("http://clientes/") };
        var clienteAdapter = new ClientesHttpAdapter(clienteHttp);

        var productoHandler = new CapturarSolicitudHandler(_ => RespuestaJson(
            """[{"id":"6750d0000000000000000001","nombre":"Cuaderno","precioVenta":15,"costoAdquisicion":10,"stock":150,"estado":true}]"""));
        using var productoHttp = new HttpClient(productoHandler) { BaseAddress = new Uri("http://productos/") };
        var productoAdapter = new ProductosHttpAdapter(productoHttp);

        var cliente = await clienteAdapter.ObtenerAsync(1);
        var productos = await productoAdapter.ObtenerParaVentaAsync(
            ["6750d0000000000000000001"]);

        Assert.True(cliente.IsSuccess);
        Assert.Equal("Universidad Mayor", cliente.Valor.RazonSocial);
        Assert.Equal("api/clientes/1", clienteHandler.UltimaSolicitud!.RequestUri!.PathAndQuery.TrimStart('/'));
        Assert.True(productos.IsSuccess);
        Assert.Equal(15m, Assert.Single(productos.Valor).PrecioVenta);
        Assert.Contains("api/productos/para-venta?ids=6750d0000000000000000001",
            productoHandler.UltimaSolicitud!.RequestUri!.PathAndQuery);
    }

    private static HttpResponseMessage RespuestaJson(string json) => new(HttpStatusCode.OK)
    {
        Content = new StringContent(json, Encoding.UTF8, "application/json")
    };

    private sealed class CapturarSolicitudHandler(
        Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
    {
        public HttpRequestMessage? UltimaSolicitud { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            UltimaSolicitud = request;
            return Task.FromResult(responder(request));
        }
    }
}
