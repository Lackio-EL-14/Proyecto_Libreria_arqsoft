using System.Net;
using Microsoft.Extensions.Http.Resilience;
using Polly;
using Polly.CircuitBreaker;
using Polly.Retry;
using Polly.Timeout;

namespace Libreria.Client.Adapters.DependencyInjection;

public static class ResilienciaHttpExtensions
{
    private const string PipelineName = "resiliencia-http";

    private static readonly HashSet<HttpMethod> SafeMethods =
    [
        HttpMethod.Get,
        HttpMethod.Head,
        HttpMethod.Options
    ];

    private static readonly Dictionary<string, string> ServiceBySegment = new(StringComparer.OrdinalIgnoreCase)
    {
        ["clientes"] = "clientes",
        ["proveedores"] = "proveedores",
        ["productos"] = "productos",
        ["categorias"] = "productos",
        ["marcas"] = "productos",
        ["historico"] = "productos",
        ["usuarios"] = "usuarios",
        ["ventas"] = "ventas",
        ["reportes"] = "reportes"
    };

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

        builder
            .AddResilienceHandler(PipelineName, (pipelineBuilder, context) =>
                ConfigurePipeline(pipelineBuilder, context, opciones))
            .SelectPipelineBy(_ => ResolveServiceKey);

        return builder;
    }

    public static string ResolveServiceKey(HttpRequestMessage? request)
    {
        var segment = ExtractApiSegment(request?.RequestUri?.AbsolutePath);
        return ServiceBySegment.GetValueOrDefault(segment, "general");
    }

    private static void ConfigurePipeline(
        ResiliencePipelineBuilder<HttpResponseMessage> pipelineBuilder,
        ResilienceHandlerContext context,
        OpcionesResilienciaHttp options)
    {
        var logger = context.ServiceProvider
            .GetRequiredService<ILoggerFactory>()
            .CreateLogger("Libreria.Client.ResilienciaHttp");

        pipelineBuilder.AddTimeout(options.TimeoutTotal);
        AddRetryIfEnabled(pipelineBuilder, options, logger);
        pipelineBuilder.AddCircuitBreaker(CreateCircuitBreakerOptions(options, logger));
        pipelineBuilder.AddTimeout(options.TimeoutPorIntento);
    }

    private static void AddRetryIfEnabled(
        ResiliencePipelineBuilder<HttpResponseMessage> pipelineBuilder,
        OpcionesResilienciaHttp options,
        ILogger logger)
    {
        if (options.MaxReintentos > 0)
        {
            pipelineBuilder.AddRetry(CreateRetryOptions(options, logger));
        }
    }

    private static HttpRetryStrategyOptions CreateRetryOptions(
        OpcionesResilienciaHttp options,
        ILogger logger) => new()
    {
        MaxRetryAttempts = options.MaxReintentos,
        Delay = options.EsperaBaseReintento,
        BackoffType = DelayBackoffType.Exponential,
        UseJitter = true,
        ShouldHandle = args => ValueTask.FromResult(ShouldRetry(args)),
        OnRetry = args => LogRetry(logger, args)
    };

    private static HttpCircuitBreakerStrategyOptions CreateCircuitBreakerOptions(
        OpcionesResilienciaHttp options,
        ILogger logger) => new()
    {
        FailureRatio = options.ProporcionFallas,
        MinimumThroughput = options.MinimoPeticiones,
        SamplingDuration = options.VentanaMuestreo,
        BreakDuration = options.DuracionCircuitoAbierto,
        ShouldHandle = args => ValueTask.FromResult(ShouldBreak(args)),
        OnOpened = args => LogCircuitOpened(logger, args),
        OnHalfOpened = args => LogCircuitHalfOpened(logger, args),
        OnClosed = args => LogCircuitClosed(logger, args)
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

    private static string ExtractApiSegment(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return string.Empty;
        }

        var segments = path.Split('/', StringSplitOptions.RemoveEmptyEntries);
        return segments.Length >= 2 ? segments[1] : string.Empty;
    }

    private static ValueTask LogRetry(ILogger logger, OnRetryArguments<HttpResponseMessage> args)
    {
        var service = ResolveServiceKey(args.Context.GetRequestMessage());
        logger.LogWarning(
            args.Outcome.Exception,
            "Reintento {Intento} para el servicio {Servicio} tras esperar {EsperaMs} ms (estado HTTP: {EstadoHttp}).",
            args.AttemptNumber + 1,
            service,
            Math.Round(args.RetryDelay.TotalMilliseconds),
            args.Outcome.Result?.StatusCode);
        return ValueTask.CompletedTask;
    }

    private static ValueTask LogCircuitOpened(
        ILogger logger,
        OnCircuitOpenedArguments<HttpResponseMessage> args)
    {
        var service = ResolveServiceKey(args.Context.GetRequestMessage());
        logger.LogWarning(
            args.Outcome.Exception,
            "Circuito HTTP ABIERTO para el servicio {Servicio} durante {DuracionSegundos} s.",
            service,
            args.BreakDuration.TotalSeconds);
        return ValueTask.CompletedTask;
    }

    private static ValueTask LogCircuitHalfOpened(
        ILogger logger,
        OnCircuitHalfOpenedArguments args)
    {
        var service = ResolveServiceKey(args.Context.GetRequestMessage());
        logger.LogInformation(
            "Circuito HTTP SEMIABIERTO para el servicio {Servicio}; verificando recuperación.",
            service);
        return ValueTask.CompletedTask;
    }

    private static ValueTask LogCircuitClosed(
        ILogger logger,
        OnCircuitClosedArguments<HttpResponseMessage> args)
    {
        var service = ResolveServiceKey(args.Context.GetRequestMessage());
        logger.LogInformation(
            "Circuito HTTP CERRADO para el servicio {Servicio}; operación normal restaurada.",
            service);
        return ValueTask.CompletedTask;
    }
}
