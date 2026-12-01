using Libreria.Servicio.Reportes.Application.Abstractions;
using Libreria.Servicio.Reportes.Infrastructure.Seguridad;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Libreria.Servicio.Reportes.Tests.Api;

/// <summary>Solo para pruebas: dos rutas protegidas con las políticas reales del servicio.</summary>
[ApiController]
[Route("api/prueba-seguridad")]
public sealed class ControladorDePrueba(IUsuarioActual usuarioActual) : ControllerBase
{
    [HttpGet("comprobante")]
    [Authorize(Policy = SeguridadJwtExtensions.GestionVentas)]
    public IActionResult Comprobante() => Ok(new UsuarioDePrueba(usuarioActual.UsuarioId, usuarioActual.NombreUsuario));

    [HttpGet("administrador")]
    [Authorize(Policy = SeguridadJwtExtensions.SoloAdministrador)]
    public IActionResult Administrador() => Ok(new UsuarioDePrueba(usuarioActual.UsuarioId, usuarioActual.NombreUsuario));
}

public sealed record UsuarioDePrueba(int? UsuarioId, string? NombreUsuario);
