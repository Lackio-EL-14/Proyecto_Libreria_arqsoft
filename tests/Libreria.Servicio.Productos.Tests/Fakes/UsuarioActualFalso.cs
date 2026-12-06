using Libreria.Servicio.Productos.Application.Abstractions;

namespace Libreria.Servicio.Productos.Tests.Fakes;

public sealed class UsuarioActualFalso(
    int? usuarioId = 1) : IUsuarioActual
{
    public int? UsuarioId { get; } = usuarioId;

    public string? NombreUsuario =>
        UsuarioId is > 0 ? "admin" : null;

    public string? Iniciales =>
        UsuarioId is > 0 ? "A" : null;
}
