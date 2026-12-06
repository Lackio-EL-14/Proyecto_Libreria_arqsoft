using System.Net;
using Libreria.Client.Adapters.DependencyInjection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Polly.CircuitBreaker;
using Polly.Timeout;

namespace Libreria.Client.Tests.Resiliencia;

public sealed class ResilienciaHttpClientTests
{
    [Fact]
    public async Task Get_retries_transient_503_and_recovers_on_subsequent_200()
    {
        var handler = new CountingHandler(attempt =>
            attempt <= 2 ? HttpStatusCode.ServiceUnavailable : HttpStatusCode.OK);
        var loggerProvider = new MemoryLoggerProvider();
        using var provider = BuildProvider(handler, FastOptions(), loggerProvider);
        var client = provider.GetRequiredService<IHttpClientFactory>().CreateClient("TestGateway");

        var response = await client.GetAsync("api/productos");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(3, handler.Calls);
        Assert.Contains(loggerProvider.Messages, message => message.Contains("Reintento", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("POST")]
    [InlineData("PUT")]
    [InlineData("PATCH")]
    [InlineData("DELETE")]
    public async Task Non_safe_methods_never_retry_on_503(string verb)
    {
        var handler = new CountingHandler(_ => HttpStatusCode.ServiceUnavailable);
        using var provider = BuildProvider(handler, FastOptions());
        var client = provider.GetRequiredService<IHttpClientFactory>().CreateClient("TestGateway");

        var response = await client.SendAsync(new HttpRequestMessage(new HttpMethod(verb), "api/ventas"));

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal(1, handler.Calls);
    }

    [Theory]
    [InlineData(HttpStatusCode.BadRequest)]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.Forbidden)]
    [InlineData(HttpStatusCode.NotFound)]
    [InlineData(HttpStatusCode.Conflict)]
    public async Task Business_client_errors_do_not_retry_or_open_circuit(HttpStatusCode statusCode)
    {
        var handler = new CountingHandler(_ => statusCode);
        using var provider = BuildProvider(handler, FastOptions());
        var client = provider.GetRequiredService<IHttpClientFactory>().CreateClient("TestGateway");

        for (var i = 0; i < 4; i++)
        {
            var response = await client.GetAsync("api/productos");
            Assert.Equal(statusCode, response.StatusCode);
        }

        Assert.Equal(4, handler.Calls);
    }

    [Fact]
    public async Task Circuit_opens_for_failing_service_isolates_others_and_recovers_after_break()
    {
        var productosDown = true;
        var handler = new RoutingHandler(request => ResolveRouteStatus(request, productosDown));
        var loggerProvider = new MemoryLoggerProvider();
        var options = FastOptions(breakSeconds: 1, maxRetries: 0, minThroughput: 3);
        using var provider = BuildProvider(handler, options, loggerProvider);
        var client = provider.GetRequiredService<IHttpClientFactory>().CreateClient("TestGateway");

        for (var i = 0; i < 3; i++)
        {
            var failed = await client.GetAsync("api/productos");
            Assert.Equal(HttpStatusCode.ServiceUnavailable, failed.StatusCode);
        }

        await Assert.ThrowsAsync<BrokenCircuitException>(() => client.GetAsync("api/productos"));
        Assert.Contains(loggerProvider.Messages, message => message.Contains("ABIERTO", StringComparison.Ordinal));

        var usuariosResponse = await client.GetAsync("api/usuarios/1/sesion-activa");
        Assert.Equal(HttpStatusCode.OK, usuariosResponse.StatusCode);

        productosDown = false;
        await Task.Delay(TimeSpan.FromMilliseconds(1200));

        var recovered = await client.GetAsync("api/productos");
        Assert.Equal(HttpStatusCode.OK, recovered.StatusCode);
        Assert.Contains(loggerProvider.Messages, message => message.Contains("SEMIABIERTO", StringComparison.Ordinal));
        Assert.Contains(loggerProvider.Messages, message => message.Contains("CERRADO", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Attempt_timeout_throws_timeout_rejected_for_slow_response()
    {
        var handler = new SlowHandler(TimeSpan.FromSeconds(5));
        var options = FastOptions(attemptTimeoutSeconds: 1, totalTimeoutSeconds: 3, maxRetries: 0);
        using var provider = BuildProvider(handler, options);
        var client = provider.GetRequiredService<IHttpClientFactory>().CreateClient("TestGateway");

        await Assert.ThrowsAsync<TimeoutRejectedException>(() => client.GetAsync("api/productos"));
    }

    [Theory]
    [InlineData("http://localhost:5080/api/productos", "productos")]
    [InlineData("http://localhost:5080/api/categorias", "productos")]
    [InlineData("http://localhost:5080/api/marcas", "productos")]
    [InlineData("http://localhost:5080/api/historico/1", "productos")]
    [InlineData("http://localhost:5080/api/clientes/2", "clientes")]
    [InlineData("http://localhost:5080/api/usuarios/1/sesion-activa", "usuarios")]
    [InlineData("http://localhost:5080/salud", "general")]
    public void ResolveServiceKey_maps_api_paths_to_expected_service(string url, string expectedKey)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, url);

        Assert.Equal(expectedKey, ResilienciaHttpExtensions.ResolveServiceKey(request));
    }

    private static HttpStatusCode ResolveRouteStatus(HttpRequestMessage request, bool productosDown) =>
        request.RequestUri!.AbsolutePath.StartsWith("/api/productos", StringComparison.OrdinalIgnoreCase) && productosDown
            ? HttpStatusCode.ServiceUnavailable
            : HttpStatusCode.OK;

    private static OpcionesResilienciaHttp FastOptions(
        int attemptTimeoutSeconds = 5,
        int totalTimeoutSeconds = 15,
        int maxRetries = 2,
        int minThroughput = 3,
        int breakSeconds = 5) => new()
    {
        TimeoutPorIntentoSegundos = attemptTimeoutSeconds,
        TimeoutTotalSegundos = totalTimeoutSeconds,
        MaxReintentos = maxRetries,
        EsperaBaseReintentoMs = 20,
        ProporcionFallas = 0.5,
        MinimoPeticiones = minThroughput,
        VentanaMuestreoSegundos = 30,
        DuracionCircuitoAbiertoSegundos = breakSeconds
    };

    private static ServiceProvider BuildProvider(
        HttpMessageHandler primaryHandler,
        OpcionesResilienciaHttp options,
        MemoryLoggerProvider? loggerProvider = null)
    {
        var services = new ServiceCollection();
        services.AddLogging(logging => RegisterTestLogger(logging, loggerProvider));
        services
            .AddHttpClient("TestGateway", client =>
            {
                client.BaseAddress = new Uri("http://localhost:5080/");
                client.Timeout = Timeout.InfiniteTimeSpan;
            })
            .ConfigurePrimaryHttpMessageHandler(() => primaryHandler)
            .AddResilienciaHttp(options);
        return services.BuildServiceProvider();
    }

    private static void RegisterTestLogger(ILoggingBuilder logging, MemoryLoggerProvider? loggerProvider)
    {
        logging.SetMinimumLevel(LogLevel.Information);
        if (loggerProvider is not null)
        {
            logging.AddProvider(loggerProvider);
        }
    }

    private sealed class CountingHandler(Func<int, HttpStatusCode> responder) : HttpMessageHandler
    {
        public int Calls { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls++;
            return Task.FromResult(new HttpResponseMessage(responder(Calls)) { RequestMessage = request });
        }
    }

    private sealed class RoutingHandler(Func<HttpRequestMessage, HttpStatusCode> responder) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(responder(request)) { RequestMessage = request });
    }

    private sealed class SlowHandler(TimeSpan delay) : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            await Task.Delay(delay, cancellationToken);
            return new HttpResponseMessage(HttpStatusCode.OK) { RequestMessage = request };
        }
    }

    private sealed class MemoryLoggerProvider : ILoggerProvider
    {
        public List<string> Messages { get; } = [];

        public ILogger CreateLogger(string categoryName) => new MemoryLogger(Messages);

        public void Dispose()
        {
        }
    }

    private sealed class MemoryLogger(List<string> messages) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            messages.Add(formatter(state, exception));
        }
    }
}
