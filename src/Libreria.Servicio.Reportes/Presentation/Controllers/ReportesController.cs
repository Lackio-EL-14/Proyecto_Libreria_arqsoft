using Libreria.Servicio.Reportes.Application.Facades;
using Libreria.Servicio.Reportes.Domain;
using Libreria.Servicio.Reportes.Infrastructure.Seguridad;
using Libreria.Servicio.Reportes.Presentation.Comun;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Libreria.Servicio.Reportes.Presentation.Controllers;

[ApiController]
[Route("api/reportes")]
public sealed class ReportesController(ReporteFacade reportes) : ControllerBase
{
    [HttpGet("comprobante/{ventaId:int}")]
    [Authorize(Policy = SeguridadJwtExtensions.GestionVentas)]
    public async Task<IActionResult> ObtenerComprobante(int ventaId, CancellationToken ct)
    {
        var datos = await reportes.ObtenerComprobanteAsync(ventaId, ct);
        if (datos.IsError) return datos.AProblemDetails();

        var pdf = reportes.GenerarComprobante(datos.Valor);
        return pdf.AActionResult(bytes => File(bytes, "application/pdf", $"comprobante-venta-{ventaId}.pdf"));
    }

    [HttpGet("ventas-por-cliente")]
    [Authorize(Policy = SeguridadJwtExtensions.SoloAdministrador)]
    public async Task<IActionResult> ObtenerVentasPorCliente(
        [FromQuery] DateOnly? desde, [FromQuery] DateOnly? hasta,
        [FromQuery] string orden = "Monto", [FromQuery] bool descendente = true,
        CancellationToken ct = default)
    {
        if (desde is null || hasta is null)
            return Result.Error("Debe indicar las fechas desde y hasta.").AProblemDetails();
        var datos = await reportes.ObtenerVentasPorClienteAsync(desde.Value, hasta.Value, orden, descendente, ct);
        if (datos.IsError) return datos.AProblemDetails();
        var pdf = reportes.GenerarVentasPorCliente(datos.Valor, desde.Value, hasta.Value, orden, descendente);
        return pdf.AActionResult(bytes => File(bytes, "application/pdf", "ventas-por-cliente.pdf"));
    }

    [HttpGet("ventas-por-categoria")]
    [Authorize(Policy = SeguridadJwtExtensions.SoloAdministrador)]
    public async Task<IActionResult> ObtenerVentasPorCategoria(
        [FromQuery] DateOnly? desde, [FromQuery] DateOnly? hasta, CancellationToken ct = default)
    {
        if (desde is null || hasta is null)
            return Result.Error("Debe indicar las fechas desde y hasta.").AProblemDetails();
        var datos = await reportes.ObtenerVentasPorCategoriaAsync(desde.Value, hasta.Value, ct);
        if (datos.IsError) return datos.AProblemDetails();
        var pdf = reportes.GenerarVentasPorCategoria(datos.Valor, desde.Value, hasta.Value);
        return pdf.AActionResult(bytes => File(bytes, "application/pdf", "ventas-por-categoria.pdf"));
    }
}
