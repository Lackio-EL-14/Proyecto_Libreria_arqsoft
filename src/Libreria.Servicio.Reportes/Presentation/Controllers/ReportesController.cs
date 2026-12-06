using Libreria.Servicio.Reportes.Application.Facades;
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
}
