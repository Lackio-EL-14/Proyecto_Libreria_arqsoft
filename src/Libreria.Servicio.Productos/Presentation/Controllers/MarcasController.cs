using Libreria.Servicio.Productos.Infrastructure.Seguridad;
using Microsoft.AspNetCore.Authorization;
using Libreria.Servicio.Productos.Application.Models.Marcas;
using Libreria.Servicio.Productos.Application.UseCases.Marcas;
using Libreria.Servicio.Productos.Domain;
using Libreria.Servicio.Productos.Presentation.Comun;
using Microsoft.AspNetCore.Mvc;

namespace Libreria.Servicio.Productos.Presentation.Controllers;

[ApiController]
// US-126: solo el Administrador gestiona el inventario.
[Authorize(Policy = SeguridadJwtExtensions.SoloAdministrador)]
[Route("api/marcas")]
public sealed class MarcasController : ControllerBase
{
    private readonly ListarMarcasUseCase _listar;
    private readonly ObtenerMarcaUseCase _obtener;
    private readonly CrearMarcaUseCase _crear;
    private readonly ActualizarMarcaUseCase _actualizar;
    private readonly CambiarEstadoMarcaUseCase _cambiarEstado;

    public MarcasController(
        ListarMarcasUseCase listar,
        ObtenerMarcaUseCase obtener,
        CrearMarcaUseCase crear,
        ActualizarMarcaUseCase actualizar,
        CambiarEstadoMarcaUseCase cambiarEstado)
    {
        _listar = listar;
        _obtener = obtener;
        _crear = crear;
        _actualizar = actualizar;
        _cambiarEstado = cambiarEstado;
    }

    [HttpGet]
    public async Task<IActionResult> Listar(
        [FromQuery] string? nombre)
    {
        var resultado = await _listar.EjecutarAsync(nombre);
        return Ok(resultado);
    }

    [HttpGet("paises")]
    public IActionResult ObtenerPaises()
    {
        return Ok(PaisesMarca.Todos);
    }

    [HttpGet("{id}")]
    public async Task<IActionResult> Obtener(
        string id,
        [FromQuery] bool estadoEsperado = true)
    {
        var resultado = await _obtener.EjecutarAsync(
            id,
            estadoEsperado);

        return resultado.AActionResult(Ok);
    }

    [HttpPost]
    public async Task<IActionResult> Crear(
        [FromBody] MarcaInput input)
    {
        var resultado = await _crear.EjecutarAsync(input);

        return resultado.AActionResult(id =>
            CreatedAtAction(
                nameof(Obtener),
                new
                {
                    id,
                    estadoEsperado = true
                },
                new { id }));
    }

    [HttpPut("{id}")]
    public async Task<IActionResult> Actualizar(
        string id,
        [FromBody] MarcaInput input)
    {
        var resultado = await _actualizar.EjecutarAsync(
            id,
            input);

        return resultado.AActionResult();
    }

    [HttpPatch("{id}/estado")]
    public async Task<IActionResult> CambiarEstado(
        string id,
        [FromQuery] bool nuevoEstado)
    {
        var resultado = await _cambiarEstado.EjecutarAsync(
            id,
            nuevoEstado);

        return resultado.AActionResult();
    }
}