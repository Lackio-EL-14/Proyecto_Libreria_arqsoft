namespace Libreria.Servicio.Proveedores.Application.Ports.Secondary;

public interface IUsuarioActual
{
    int? UsuarioId { get; }
    string? NombreUsuario { get; }
    string? Iniciales { get; }
}
