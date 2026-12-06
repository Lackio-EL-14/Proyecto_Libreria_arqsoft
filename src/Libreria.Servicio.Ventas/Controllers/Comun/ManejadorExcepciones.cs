using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Polly;

namespace Libreria.Servicio.Ventas.Controllers.Comun;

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
        var error = ResolveError(excepcion, ct);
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

    public static bool EsBaseDeDatosCaida(Exception excepcion) =>
        excepcion is SqlException sql && IsTransientSqlError(sql);

    public static bool EsDependenciaCaida(Exception excepcion, CancellationToken ct) =>
        IsHttpOrResilienceError(excepcion) || IsTimeoutCancellation(excepcion, ct);

    private static ErrorDescriptor ResolveError(Exception excepcion, CancellationToken ct)
    {
        if (EsBaseDeDatosCaida(excepcion))
        {
            return new ErrorDescriptor(
                StatusCodes.Status503ServiceUnavailable,
                "La BD de Ventas no responde.",
                "El servicio de Ventas no está disponible.",
                "No se pudo conectar con la base de datos de ventas. Intente nuevamente en unos minutos.");
        }

        if (EsDependenciaCaida(excepcion, ct))
        {
            return new ErrorDescriptor(
                StatusCodes.Status503ServiceUnavailable,
                "Un microservicio del que depende Ventas no responde.",
                "Un servicio necesario no está disponible.",
                "No se pudo comunicar con un microservicio necesario. Intente nuevamente en unos minutos.");
        }

        return new ErrorDescriptor(
            StatusCodes.Status500InternalServerError,
            "Error inesperado en Ventas.",
            "Ocurrió un error inesperado.",
            "No se pudo completar la operación. Intente nuevamente.");
    }

    private static bool IsTransientSqlError(SqlException sql) =>
        sql.IsTransient || sql.Number is -2 or 53 or 10060;

    private static bool IsHttpOrResilienceError(Exception excepcion) =>
        excepcion is HttpRequestException or ExecutionRejectedException;

    private static bool IsTimeoutCancellation(Exception excepcion, CancellationToken ct) =>
        excepcion is TaskCanceledException && !ct.IsCancellationRequested;

    private sealed record ErrorDescriptor(int Status, string LogMessage, string Title, string Detail);
}
