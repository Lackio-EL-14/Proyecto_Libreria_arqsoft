namespace Libreria.Servicio.Clientes.Application.Ports.Secondary;

public interface IUsuarioActual
{
    int? UsuarioId { get; }
    string? NombreUsuario { get; }
    string? Iniciales { get; }
}
