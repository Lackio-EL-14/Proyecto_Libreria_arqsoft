using Libreria.Servicio.Productos.Domain;
using Libreria.Servicio.Productos.Infrastructure.Seguridad;
using Microsoft.AspNetCore.Authorization;
using Libreria.Servicio.Productos.Application.Models.Productos;
using Libreria.Servicio.Productos.Application.UseCases.Productos;
using Libreria.Servicio.Productos.Presentation.Comun;
using Microsoft.AspNetCore.Mvc;

namespace Libreria.Servicio.Productos.Presentation.Controllers;

[ApiController]
// US-126: solo el Administrador gestiona el inventario.
[Authorize(Policy = SeguridadJwtExtensions.SoloAdministrador)]
[Route("api/productos")]
public sealed class ProductosController : ControllerBase
{
    private readonly ObtenerListadoProductosUseCase _listar;
    private readonly ObtenerFormularioProductoUseCase _formulario;
    private readonly ObtenerDetalleProductoUseCase _obtenerDetalle;
    private readonly ObtenerProductoEdicionUseCase _obtenerEdicion;
    private readonly CrearProductoUseCase _crear;
    private readonly ActualizarProductoUseCase _actualizar;
    private readonly CambiarEstadoProductoUseCase _cambiarEstado;

    public ProductosController(
        ObtenerListadoProductosUseCase listar,
        ObtenerFormularioProductoUseCase formulario,
        ObtenerDetalleProductoUseCase obtenerDetalle,
        ObtenerProductoEdicionUseCase obtenerEdicion,
        CrearProductoUseCase crear,
        ActualizarProductoUseCase actualizar,
        CambiarEstadoProductoUseCase cambiarEstado)
    {
        _listar = listar;
        _formulario = formulario;
        _obtenerDetalle = obtenerDetalle;
        _obtenerEdicion = obtenerEdicion;
        _crear = crear;
        _actualizar = actualizar;
        _cambiarEstado = cambiarEstado;
    }

    // Front Productos: listado + filtros + ordenación (orden=nombre|categoria|marca|perecedero|estado|stock|precio|costo).
    [HttpGet]
    public async Task<IActionResult> Listar(
        [FromQuery] string? busqueda,
        [FromQuery] string? categoriaId,
        [FromQuery] string? marcaId,
        [FromQuery] bool? estado,
        [FromQuery] OrdenProductos orden = OrdenProductos.Nombre,
        [FromQuery] bool descendente = false)
    {
        var errores = new Dictionary<string, string>();

        if (categoriaId is not null &&
            !IdentificadorMongo.EsValido(categoriaId))
        {
            errores[nameof(categoriaId)] =
                "El identificador de categoría no es válido.";
        }

        if (marcaId is not null &&
            !IdentificadorMongo.EsValido(marcaId))
        {
            errores[nameof(marcaId)] =
                "El identificador de marca no es válido.";
        }

        if (errores.Count > 0)
            return Result.Validacion(errores).AActionResult();

        var resultado = await _listar.EjecutarAsync(
            busqueda,
            categoriaId,
            marcaId,
            estado,
            orden,
            descendente);

        return Ok(resultado);
    }

    [HttpGet("formulario")]
    public async Task<IActionResult> ObtenerFormulario()
    {
        var resultado = await _formulario.EjecutarAsync();
        return Ok(resultado);
    }

    [HttpGet("{id}")]
    public async Task<IActionResult> Obtener(string id)
    {
        var resultado =
            await _obtenerDetalle.EjecutarAsync(id);

        return resultado.AActionResult(Ok);
    }

    [HttpGet("{id}/edicion")]
    public async Task<IActionResult> ObtenerEdicion(string id)
    {
        var resultado =
            await _obtenerEdicion.EjecutarAsync(id);

        return resultado.AActionResult(Ok);
    }

    [HttpPost]
    public async Task<IActionResult> Crear(
        [FromBody] ProductoInput input)
    {
        var resultado =
            await _crear.EjecutarAsync(input);

        return resultado.AActionResult(id =>
            CreatedAtAction(
                nameof(Obtener),
                new { id },
                new { id }));
    }

    [HttpPut("{id}")]
    public async Task<IActionResult> Actualizar(
        string id,
        [FromBody] ProductoInput input)
    {
        var resultado =
            await _actualizar.EjecutarAsync(
                id,
                input);

        return resultado.AActionResult();
    }

    // Ruta histórica que ya consume el Front.
    [HttpPatch("{id}/baja")]
    public async Task<IActionResult> DarDeBaja(string id)
    {
        var resultado =
            await _cambiarEstado.EjecutarAsync(
                id,
                false);

        return resultado.AActionResult();
    }

    // Permite también reactivación sin cambiar la ruta /baja existente.
    [HttpPatch("{id}/estado")]
    public async Task<IActionResult> CambiarEstado(
        string id,
        [FromQuery] bool nuevoEstado)
    {
        var resultado =
            await _cambiarEstado.EjecutarAsync(
                id,
                nuevoEstado);

        return resultado.AActionResult();
    }

}
