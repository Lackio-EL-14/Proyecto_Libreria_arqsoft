using Libreria.Servicio.Ventas.Application.Models.Ventas;
using Libreria.Servicio.Ventas.Application.Ports.Primary;
using Libreria.Servicio.Ventas.Controllers.Comun;
using Libreria.Servicio.Ventas.Infrastructure.Seguridad;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Libreria.Servicio.Ventas.Controllers;

[ApiController]
[Route("api/ventas")]
[Authorize(Policy = SeguridadJwtExtensions.GestionVentas)]
public sealed class VentasController : ControllerBase
{
    private readonly IVentaConsultasFacade _consultas;
    private readonly IAnularVentaUseCase _anularVenta;

    public VentasController(
        IVentaConsultasFacade consultas,
        IAnularVentaUseCase anularVenta)
    {
        _consultas = consultas;
        _anularVenta = anularVenta;
    }

    [HttpGet]
    public async Task<IActionResult> Listar(
        [FromQuery] DateOnly? desde = null,
        [FromQuery] DateOnly? hasta = null,
        [FromQuery] string? estado = null,
        [FromQuery] string? orden = null,
        [FromQuery] bool descendente = true,
        CancellationToken cancellationToken = default)
    {
        var resultado = await _consultas.ListarAsync(
            new FiltroVentasInput(desde, hasta, estado, orden, descendente),
            cancellationToken);
        return resultado.AActionResult(ventas => Ok(ventas));
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> Obtener(
        int id,
        CancellationToken cancellationToken = default)
    {
        var esAdministrador = User.IsInRole(SeguridadJwtExtensions.RolAdministrador);
        var resultado = await _consultas.ObtenerDetalleAsync(id, esAdministrador, cancellationToken);
        return resultado.AActionResult(detalle => Ok(detalle));
    }

    [HttpGet("{id:int}/comprobante-datos")]
    public async Task<IActionResult> ObtenerComprobante(
        int id,
        CancellationToken cancellationToken = default)
    {
        var resultado = await _consultas.ObtenerComprobanteAsync(id, cancellationToken);
        return resultado.AActionResult(comprobante => Ok(comprobante));
    }

    [HttpPost("{id:int}/anular")]
    [Authorize(Policy = SeguridadJwtExtensions.SoloAdministrador)]
    public async Task<IActionResult> Anular(
        int id,
        [FromBody] AnularVentaInput? input,
        CancellationToken cancellationToken = default)
    {
        var resultado = await _anularVenta.EjecutarAsync(id, input, cancellationToken);
        return resultado.AActionResult(iniciada => StatusCode(
            StatusCodes.Status202Accepted,
            iniciada));
    }
}
