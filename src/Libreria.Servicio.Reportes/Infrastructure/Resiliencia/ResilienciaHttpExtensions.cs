using System.Net;
using Microsoft.Extensions.Http.Resilience;
using Polly;
using Polly.CircuitBreaker;
using Polly.Retry;
using Polly.Timeout;

namespace Libreria.Servicio.Reportes.Infrastructure.Resiliencia;

public static class ResilienciaHttpExtensions
{
    private const string PipelineName = "resiliencia-http";

    private static readonly HashSet<HttpMethod> SafeMethods =
    [
        HttpMethod.Get,
        HttpMethod.Head,
        HttpMethod.Options
    ];

    public static IHttpClientBuilder AddResilienciaHttp(
        this IHttpClientBuilder builder,
        IConfiguration? configuration = null) =>
        builder.AddResilienciaHttp(OpcionesResilienciaHttp.Desde(configuration));

    public static IHttpClientBuilder AddResilienciaHttp(
        this IHttpClientBuilder builder,
        OpcionesResilienciaHttp opciones)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(opciones);

        var clientName = builder.Name;
        builder.AddResilienceHandler(PipelineName, (pipelineBuilder, context) =>
            ConfigurePipeline(pipelineBuilder, context, opciones, clientName));

        return builder;
    }

    private static void ConfigurePipeline(
        ResiliencePipelineBuilder<HttpResponseMessage> pipelineBuilder,
        ResilienceHandlerContext context,
        OpcionesResilienciaHttp options,
        string clientName)
    {
        var logger = context.ServiceProvider
            .GetRequiredService<ILoggerFactory>()
            .CreateLogger("Libreria.Servicio.Reportes.ResilienciaHttp");

        pipelineBuilder.AddTimeout(options.TimeoutTotal);
        AddRetryIfEnabled(pipelineBuilder, options, logger, clientName);
        pipelineBuilder.AddCircuitBreaker(CreateCircuitBreakerOptions(options, logger, clientName));
        pipelineBuilder.AddTimeout(options.TimeoutPorIntento);
    }

    private static void AddRetryIfEnabled(
        ResiliencePipelineBuilder<HttpResponseMessage> pipelineBuilder,
        OpcionesResilienciaHttp options,
        ILogger logger,
        string clientName)
    {
        if (options.MaxReintentos > 0)
        {
            pipelineBuilder.AddRetry(CreateRetryOptions(options, logger, clientName));
        }
    }

    private static HttpRetryStrategyOptions CreateRetryOptions(
        OpcionesResilienciaHttp options,
        ILogger logger,
        string clientName) => new()
    {
        MaxRetryAttempts = options.MaxReintentos,
        Delay = options.EsperaBaseReintento,
        BackoffType = DelayBackoffType.Exponential,
        UseJitter = true,
        ShouldHandle = args => ValueTask.FromResult(ShouldRetry(args)),
        OnRetry = args => LogRetry(logger, clientName, args)
    };

    private static HttpCircuitBreakerStrategyOptions CreateCircuitBreakerOptions(
        OpcionesResilienciaHttp options,
        ILogger logger,
        string clientName) => new()
    {
        FailureRatio = options.ProporcionFallas,
        MinimumThroughput = options.MinimoPeticiones,
        SamplingDuration = options.VentanaMuestreo,
        BreakDuration = options.DuracionCircuitoAbierto,
        ShouldHandle = args => ValueTask.FromResult(ShouldBreak(args)),
        OnOpened = args => LogCircuitOpened(logger, clientName, args),
        OnHalfOpened = _ => LogCircuitHalfOpened(logger, clientName),
        OnClosed = _ => LogCircuitClosed(logger, clientName)
    };

    private static bool ShouldRetry(RetryPredicateArguments<HttpResponseMessage> args) =>
        IsSafeMethod(ResolveRequestMethod(args)) && IsTransientOutcome(args.Outcome);

    private static bool ShouldBreak(CircuitBreakerPredicateArguments<HttpResponseMessage> args) =>
        IsTransientOutcome(args.Outcome);

    private static HttpMethod? ResolveRequestMethod(RetryPredicateArguments<HttpResponseMessage> args) =>
        args.Context.GetRequestMessage()?.Method ?? args.Outcome.Result?.RequestMessage?.Method;

    private static bool IsSafeMethod(HttpMethod? method) =>
        method is not null && SafeMethods.Contains(method);

    private static bool IsTransientOutcome(Outcome<HttpResponseMessage> outcome) =>
        IsTransientException(outcome.Exception) || IsTransientResponse(outcome.Result);

    private static bool IsTransientException(Exception? exception) =>
        exception is HttpRequestException or TimeoutRejectedException;

    private static bool IsTransientResponse(HttpResponseMessage? response) =>
        response is not null && IsTransientStatusCode(response.StatusCode);

    private static bool IsTransientStatusCode(HttpStatusCode statusCode) =>
        (int)statusCode >= 500 || IsRetryableClientError(statusCode);

    private static bool IsRetryableClientError(HttpStatusCode statusCode) =>
        statusCode is HttpStatusCode.RequestTimeout or HttpStatusCode.TooManyRequests;

    private static ValueTask LogRetry(
        ILogger logger,
        string clientName,
        OnRetryArguments<HttpResponseMessage> args)
    {
        logger.LogWarning(
            args.Outcome.Exception,
            "Reintento {Intento} hacia {Servicio} tras esperar {EsperaMs} ms (estado HTTP: {EstadoHttp}).",
            args.AttemptNumber + 1,
            clientName,
            Math.Round(args.RetryDelay.TotalMilliseconds),
            args.Outcome.Result?.StatusCode);
        return ValueTask.CompletedTask;
    }

    private static ValueTask LogCircuitOpened(
        ILogger logger,
        string clientName,
        OnCircuitOpenedArguments<HttpResponseMessage> args)
    {
        logger.LogWarning(
            args.Outcome.Exception,
            "Circuito HTTP ABIERTO hacia {Servicio} durante {DuracionSegundos} s.",
            clientName,
            args.BreakDuration.TotalSeconds);
        return ValueTask.CompletedTask;
    }

    private static ValueTask LogCircuitHalfOpened(ILogger logger, string clientName)
    {
        logger.LogInformation(
            "Circuito HTTP SEMIABIERTO hacia {Servicio}; verificando recuperación.",
            clientName);
        return ValueTask.CompletedTask;
    }

    private static ValueTask LogCircuitClosed(ILogger logger, string clientName)
    {
        logger.LogInformation(
            "Circuito HTTP CERRADO hacia {Servicio}; operación normal restaurada.",
            clientName);
        return ValueTask.CompletedTask;
    }
}
