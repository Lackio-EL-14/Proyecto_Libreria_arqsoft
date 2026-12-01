using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace Libreria.Servicio.Reportes.Presentation.Comun;

/// <summary>
/// Errores que no son reglas de negocio (contrato 6.5): si un microservicio del que depende el reporte
/// (Ventas, Clientes o Productos) no responde → 503; cualquier otra excepción → 500. Ambos con
/// <see cref="ProblemDetails"/> y sin detalles internos.
/// </summary>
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
        var dependenciaCaida = EsServicioCaido(excepcion, ct);

        _logger.LogError(
            excepcion,
            dependenciaCaida
                ? "Un microservicio del que depende Reportes no responde."
                : "Error inesperado en Reportes.");
        contexto.Response.StatusCode = dependenciaCaida
            ? StatusCodes.Status503ServiceUnavailable
            : StatusCodes.Status500InternalServerError;

        return await _problemas.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = contexto,
            Exception = excepcion,
            ProblemDetails = new ProblemDetails
            {
                Status = contexto.Response.StatusCode,
                Title = dependenciaCaida
                    ? "No se pudo generar el reporte."
                    : "Ocurrió un error inesperado.",
                Detail = dependenciaCaida
                    ? "Un servicio necesario para el reporte no está disponible. Intente nuevamente en unos minutos."
                    : "No se pudo completar la operación. Intente nuevamente."
            }
        });
    }

    /// <summary>Sin conexión o tiempo agotado al llamar a otro microservicio.</summary>
    public static bool EsServicioCaido(Exception excepcion, CancellationToken ct) =>
        excepcion is HttpRequestException
            || (excepcion is TaskCanceledException && !ct.IsCancellationRequested);
}
