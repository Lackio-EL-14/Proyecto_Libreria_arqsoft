namespace Libreria.Servicio.Productos.Application.Abstractions;

/// <summary>
/// Puerto secundario: identifica al usuario que realiza una operación.
/// La bitácora utiliza el Id del MS Usuarios, obtenido del claim
/// usuario_id del JWT o del UsuarioId de un evento de la saga.
/// </summary>
public interface IUsuarioActual
{
    int? UsuarioId { get; }
    string? NombreUsuario { get; }
    string? Iniciales { get; }
}
