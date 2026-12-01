namespace Libreria.Servicio.Usuarios.Application.Ports.Primary;

public interface ICheckActiveSessionUseCase
{
    /// <summary>Si el usuario (por su Id puro, el claim usuario_id) no está dado de baja y su rol está activo.</summary>
    Task<bool> ExecuteAsync(int userId);
}
