using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Polly;

namespace Libreria.Servicio.Reportes.Presentation.Comun;

public sealed class ManejadorExcepciones : IExceptionHandler
{
    private readonly IProblemDetailsService _problemas;
    private readonly ILogger<ManejadorExcepciones> _logger;

    public ManejadorExcepciones(IProblemDetailsService problemas, ILogger<ManejadorExcepciones> logger)
    {
        _problemas = problemas;
        _logger = logger;
    }

    public async ValueTask<bool> TryHandleAsync(HttpContext contexto, Exception excepcion, CancellationToken ct)
    {
        var error = ResolveError(EsServicioCaido(excepcion, ct));
        _logger.LogError(excepcion, error.LogMessage);
        contexto.Response.StatusCode = error.Status;

        return await _problemas.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = contexto,
            Exception = excepcion,
            ProblemDetails = new ProblemDetails
            {
                Status = error.Status,
                Title = error.Title,
                Detail = error.Detail
            }
        });
    }

    public static bool EsServicioCaido(Exception excepcion, CancellationToken ct) =>
        IsHttpOrResilienceError(excepcion) || IsTimeoutCancellation(excepcion, ct);

    private static ErrorDescriptor ResolveError(bool isUnavailable) =>
        isUnavailable
            ? new ErrorDescriptor(
                StatusCodes.Status503ServiceUnavailable,
                "Un microservicio del que depende Reportes no responde.",
                "No se pudo generar el reporte.",
                "Un servicio necesario para el reporte no está disponible. Intente nuevamente en unos minutos.")
            : new ErrorDescriptor(
                StatusCodes.Status500InternalServerError,
                "Error inesperado en Reportes.",
                "Ocurrió un error inesperado.",
                "No se pudo completar la operación. Intente nuevamente.");

    private static bool IsHttpOrResilienceError(Exception excepcion) =>
        excepcion is HttpRequestException or ExecutionRejectedException;

    private static bool IsTimeoutCancellation(Exception excepcion, CancellationToken ct) =>
        excepcion is TaskCanceledException && !ct.IsCancellationRequested;

    private sealed record ErrorDescriptor(int Status, string LogMessage, string Title, string Detail);
}
