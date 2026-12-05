using Libreria.Servicio.Clientes.Application.Models;
using Libreria.Servicio.Clientes.Application.Ports.Primary;
using Libreria.Servicio.Clientes.Controllers.Comun;
using Libreria.Servicio.Clientes.Controllers.Dtos;
using Libreria.Servicio.Clientes.Infrastructure.Seguridad;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Libreria.Servicio.Clientes.Controllers;

[ApiController]
[Authorize(Policy = SeguridadJwtExtensions.GestionClientes)]
[Route("api/clientes")]
[Produces("application/json")]
public sealed class ClientesController : ControllerBase
{
    private readonly IClienteService _clientes;

    public ClientesController(IClienteService clientes)
    {
        _clientes = clientes;
    }

    [HttpGet]
    [ProducesResponseType<IReadOnlyList<ClienteDetalle>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Listar([FromQuery] FiltroClientes filtro) =>
        Ok(await _clientes.ListarAsync(filtro));

    [HttpGet("{id:int}")]
    [ProducesResponseType<ClienteDetalle>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Obtener(int id) =>
        (await _clientes.ObtenerAsync(id)).AActionResult(cliente => Ok(cliente));

    [HttpPost]
    [ProducesResponseType<ClienteDetalle>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Registrar([FromBody] ClienteInput input) =>
        (await _clientes.RegistrarAsync(input)).AActionResult(cliente => CreatedAtAction(
            nameof(Obtener),
            new { id = cliente.Id },
            cliente));

    [HttpPut("{id:int}")]
    [ProducesResponseType<ClienteDetalle>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Actualizar(int id, [FromBody] ClienteInput input) =>
        (await _clientes.ActualizarAsync(id, input)).AActionResult(cliente => Ok(cliente));

    [HttpPatch("{id:int}/estado")]
    [Authorize(Policy = SeguridadJwtExtensions.SoloAdministrador)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> CambiarEstado(int id, [FromBody] CambioEstadoCliente cambio) =>
        (await _clientes.CambiarEstadoAsync(id, cambio.Activo!.Value)).AActionResult();
}
