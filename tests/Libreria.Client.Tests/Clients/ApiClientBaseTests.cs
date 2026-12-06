using System.Net;
using Libreria.Client.Clients.Common;
using Libreria.Client.DTOs.Common;
using Polly.CircuitBreaker;
using Polly.Timeout;

namespace Libreria.Client.Tests.Clients;

public sealed class ApiClientBaseTests
{
    [Theory]
    [InlineData(HttpStatusCode.BadGateway)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    [InlineData(HttpStatusCode.GatewayTimeout)]
    public async Task Un_error_del_gateway_se_traduce_a_servicio_no_disponible(HttpStatusCode estado)
    {
        var cliente = CrearCliente(estado);

        var error = await Assert.ThrowsAsync<ServicioNoDisponibleException>(
            () => cliente.GetAsync<object>("api/clientes"));

        Assert.Equal("Clientes", error.Servicio);
        var causa = Assert.IsType<HttpRequestException>(error.InnerException);
        Assert.Equal(estado, causa.StatusCode);
    }

    [Theory]
    [InlineData(HttpStatusCode.BadRequest)]
    [InlineData(HttpStatusCode.NotFound)]
    [InlineData(HttpStatusCode.Conflict)]
    [InlineData(HttpStatusCode.InternalServerError)]
    public async Task Los_demas_errores_siguen_siendo_ApiClientException(HttpStatusCode estado)
    {
        var cliente = CrearCliente(estado);

        var error = await Assert.ThrowsAsync<ApiClientException>(
            () => cliente.GetAsync<object>("api/clientes"));

        Assert.Equal(estado, error.StatusCode);
    }

    [Fact]
    public async Task Un_error_de_red_sigue_siendo_servicio_no_disponible()
    {
        var cliente = CrearClienteConExcepcion(new HttpRequestException("Conexión rechazada."));

        await Assert.ThrowsAsync<ServicioNoDisponibleException>(
            () => cliente.GetAsync<object>("api/clientes"));
    }

    [Fact]
    public async Task Read_translates_broken_circuit_to_servicio_no_disponible()
    {
        var cliente = CrearClienteConExcepcion(new BrokenCircuitException("Circuito abierto."));

        var error = await Assert.ThrowsAsync<ServicioNoDisponibleException>(
            () => cliente.GetAsync<object>("api/productos"));

        Assert.Equal("Clientes", error.Servicio);
        Assert.IsType<BrokenCircuitException>(error.InnerException);
    }

    [Fact]
    public async Task Read_translates_timeout_rejected_to_servicio_no_disponible()
    {
        var cliente = CrearClienteConExcepcion(new TimeoutRejectedException("Tiempo agotado."));

        var error = await Assert.ThrowsAsync<ServicioNoDisponibleException>(
            () => cliente.GetAsync<object>("api/productos"));

        Assert.IsType<TimeoutRejectedException>(error.InnerException);
    }

    [Fact]
    public async Task Write_translates_broken_circuit_to_friendly_resultado_api()
    {
        var cliente = CrearClienteConExcepcion(new BrokenCircuitException("Circuito abierto."));

        var resultado = await cliente.EnviarPostDePruebaAsync();

        Assert.False(resultado.Exitoso);
        Assert.Equal(
            "El servicio de Clientes no está disponible en este momento. Intente nuevamente en unos minutos.",
            resultado.Errores[string.Empty]);
    }

    [Fact]
    public async Task Post_with_response_translates_timeout_rejected_to_friendly_resultado_api()
    {
        var cliente = CrearClienteConExcepcion(new TimeoutRejectedException("Tiempo agotado."));

        var (resultado, valor) = await cliente.EnviarPostConRespuestaDePruebaAsync();

        Assert.False(resultado.Exitoso);
        Assert.Null(valor);
        Assert.Contains("no está disponible", resultado.Errores[string.Empty]);
    }

    private static ClientePrueba CrearCliente(HttpStatusCode estado) =>
        new(new HttpClient(new ManejadorConEstado(estado)) { BaseAddress = new Uri("http://localhost:5080/") });

    private static ClientePrueba CrearClienteConExcepcion(Exception exception) =>
        new(new HttpClient(new ManejadorQueFalla(exception)) { BaseAddress = new Uri("http://localhost:5080/") });

    private sealed class ClientePrueba(HttpClient http) : ApiClientBase(http, "Clientes")
    {
        public Task<ResultadoApi> EnviarPostDePruebaAsync() =>
            EnviarPostAsync("api/clientes", new { ciNit = "123" }, CancellationToken.None);

        public Task<(ResultadoApi Resultado, object? Valor)> EnviarPostConRespuestaDePruebaAsync() =>
            EnviarPostConRespuestaAsync<object, object>("api/clientes", new { ciNit = "123" }, CancellationToken.None);
    }

    private sealed class ManejadorConEstado(HttpStatusCode estado) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(estado) { Content = new StringContent(string.Empty) });
    }

    private sealed class ManejadorQueFalla(Exception exception) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            throw exception;
    }
}
