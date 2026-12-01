using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;

namespace Libreria.Servicio.Ventas.Controllers.Comun;

/// <summary>
/// Errores que no son reglas de negocio (contrato 6.5): si la BD de Ventas no responde → 503,
/// cualquier otra excepción → 500. Ambos con <see cref="ProblemDetails"/> y sin detalles internos.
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
        var bdCaida = EsBaseDeDatosCaida(excepcion);

        _logger.LogError(
            excepcion,
            bdCaida ? "La BD de Ventas no responde." : "Error inesperado en Ventas.");
        contexto.Response.StatusCode = bdCaida
            ? StatusCodes.Status503ServiceUnavailable
            : StatusCodes.Status500InternalServerError;

        return await _problemas.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = contexto,
            Exception = excepcion,
            ProblemDetails = new ProblemDetails
            {
                Status = contexto.Response.StatusCode,
                Title = bdCaida
                    ? "El servicio de Ventas no está disponible."
                    : "Ocurrió un error inesperado.",
                Detail = bdCaida
                    ? "No se pudo conectar con la base de datos de ventas. Intente nuevamente en unos minutos."
                    : "No se pudo completar la operación. Intente nuevamente."
            }
        });
    }

    /// <summary>Sin conexión con SQL Server (servidor apagado, red, tiempo agotado).</summary>
    public static bool EsBaseDeDatosCaida(Exception excepcion) =>
        excepcion is SqlException sql && (sql.IsTransient || sql.Number is -2 or 53 or 10060);
}
