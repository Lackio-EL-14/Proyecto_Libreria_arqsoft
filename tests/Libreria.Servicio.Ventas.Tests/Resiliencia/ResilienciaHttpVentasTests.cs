using System.Net;
using Libreria.Servicio.Ventas.Controllers.Comun;
using Libreria.Servicio.Ventas.Infrastructure.Resiliencia;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Polly.CircuitBreaker;
using Polly.Timeout;

namespace Libreria.Servicio.Ventas.Tests.Resiliencia;

public sealed class ResilienciaHttpVentasTests
{
    [Fact]
    public async Task Get_retries_transient_503_and_recovers_on_subsequent_200()
    {
        var handler = new CountingHandler(attempt =>
            attempt <= 2 ? HttpStatusCode.ServiceUnavailable : HttpStatusCode.OK);
        var loggerProvider = new MemoryLoggerProvider();
        using var provider = BuildProvider(handler, FastOptions(), loggerProvider);
        var client = provider.GetRequiredService<IHttpClientFactory>().CreateClient("Productos");

        var response = await client.GetAsync("api/productos/para-venta?ids=1");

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
        var client = provider.GetRequiredService<IHttpClientFactory>().CreateClient("Productos");

        var response = await client.SendAsync(new HttpRequestMessage(new HttpMethod(verb), "api/productos"));

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal(1, handler.Calls);
    }

    [Fact]
    public async Task Circuit_opens_logs_and_recovers_after_break_duration()
    {
        var isDown = true;
        var handler = new CountingHandler(_ => isDown ? HttpStatusCode.ServiceUnavailable : HttpStatusCode.OK);
        var loggerProvider = new MemoryLoggerProvider();
        var options = FastOptions(maxRetries: 0, breakSeconds: 1, minThroughput: 3);
        using var provider = BuildProvider(handler, options, loggerProvider);
        var client = provider.GetRequiredService<IHttpClientFactory>().CreateClient("Productos");

        for (var i = 0; i < 3; i++)
        {
            Assert.Equal(HttpStatusCode.ServiceUnavailable, (await client.GetAsync("api/productos")).StatusCode);
        }

        await Assert.ThrowsAsync<BrokenCircuitException>(() => client.GetAsync("api/productos"));
        Assert.Contains(loggerProvider.Messages, message => message.Contains("ABIERTO", StringComparison.Ordinal));

        isDown = false;
        await Task.Delay(TimeSpan.FromMilliseconds(1200));

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("api/productos")).StatusCode);
        Assert.Contains(loggerProvider.Messages, message => message.Contains("SEMIABIERTO", StringComparison.Ordinal));
        Assert.Contains(loggerProvider.Messages, message => message.Contains("CERRADO", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Attempt_timeout_throws_timeout_rejected_for_slow_response()
    {
        var handler = new SlowHandler(TimeSpan.FromSeconds(5));
        var options = FastOptions(attemptTimeoutSeconds: 1, totalTimeoutSeconds: 3, maxRetries: 0);
        using var provider = BuildProvider(handler, options);
        var client = provider.GetRequiredService<IHttpClientFactory>().CreateClient("Productos");

        await Assert.ThrowsAsync<TimeoutRejectedException>(() => client.GetAsync("api/productos"));
    }

    [Theory]
    [InlineData("broken")]
    [InlineData("timeout")]
    [InlineData("http")]
    [InlineData("canceled")]
    public async Task Exception_handler_returns_503_for_resilience_and_http_failures(string kind)
    {
        var problemService = new CapturingProblemDetailsService();
        var handler = new ManejadorExcepciones(problemService, NullLogger<ManejadorExcepciones>.Instance);
        var context = new DefaultHttpContext();

        var handled = await handler.TryHandleAsync(context, CreateException(kind), CancellationToken.None);

        Assert.True(handled);
        Assert.Equal(StatusCodes.Status503ServiceUnavailable, context.Response.StatusCode);
        Assert.Equal("Un servicio necesario no está disponible.", problemService.LastContext!.ProblemDetails.Title);
    }

    [Fact]
    public async Task Exception_handler_returns_500_for_unexpected_errors()
    {
        var problemService = new CapturingProblemDetailsService();
        var handler = new ManejadorExcepciones(problemService, NullLogger<ManejadorExcepciones>.Instance);
        var context = new DefaultHttpContext();

        var handled = await handler.TryHandleAsync(context, new InvalidOperationException("fallo"), CancellationToken.None);

        Assert.True(handled);
        Assert.Equal(StatusCodes.Status500InternalServerError, context.Response.StatusCode);
    }

    private static Exception CreateException(string kind) => kind switch
    {
        "broken" => new BrokenCircuitException("abierto"),
        "timeout" => new TimeoutRejectedException("agotado"),
        "http" => new HttpRequestException("rechazado"),
        _ => new TaskCanceledException("timeout")
    };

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
            .AddHttpClient("Productos", client =>
            {
                client.BaseAddress = new Uri("http://localhost:5104/");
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

    private sealed class SlowHandler(TimeSpan delay) : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            await Task.Delay(delay, cancellationToken);
            return new HttpResponseMessage(HttpStatusCode.OK) { RequestMessage = request };
        }
    }

    private sealed class CapturingProblemDetailsService : IProblemDetailsService
    {
        public ProblemDetailsContext? LastContext { get; private set; }

        public ValueTask WriteAsync(ProblemDetailsContext context)
        {
            LastContext = context;
            return ValueTask.CompletedTask;
        }

        public ValueTask<bool> TryWriteAsync(ProblemDetailsContext context)
        {
            LastContext = context;
            return ValueTask.FromResult(true);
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
