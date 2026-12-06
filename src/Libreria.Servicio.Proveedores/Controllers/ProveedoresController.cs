using Libreria.Servicio.Proveedores.Application.Models;
using Libreria.Servicio.Proveedores.Application.Ports.Primary;
using Libreria.Servicio.Proveedores.Controllers.Comun;
using Libreria.Servicio.Proveedores.Controllers.Dtos;
using Libreria.Servicio.Proveedores.Infrastructure.Seguridad;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Libreria.Servicio.Proveedores.Controllers;

[ApiController]
[Authorize(Policy = SeguridadJwtExtensions.SoloAdministrador)]
[Route("api/proveedores")]
[Produces("application/json")]
public sealed class ProveedoresController : ControllerBase
{
    private readonly IProveedorService _proveedores;

    public ProveedoresController(IProveedorService proveedores)
    {
        _proveedores = proveedores;
    }

    [HttpGet]
    public async Task<IActionResult> Listar([FromQuery] FiltroProveedores filtro) =>
        Ok(await _proveedores.ListarAsync(filtro));

    [HttpGet("{id:int}")]
    public async Task<IActionResult> Obtener(int id) =>
        (await _proveedores.ObtenerAsync(id)).AActionResult(Ok);

    [HttpPost]
    public async Task<IActionResult> Registrar([FromBody] ProveedorInput input) =>
        (await _proveedores.RegistrarAsync(input)).AActionResult(p =>
            CreatedAtAction(nameof(Obtener), new { id = p.Id }, p));

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Actualizar(int id, [FromBody] ProveedorInput input) =>
        (await _proveedores.ActualizarAsync(id, input)).AActionResult(Ok);

    [HttpPatch("{id:int}/estado")]
    public async Task<IActionResult> CambiarEstado(int id, [FromBody] CambioEstadoProveedor cambio) =>
        (await _proveedores.CambiarEstadoAsync(id, cambio.Activo!.Value)).AActionResult();
}
