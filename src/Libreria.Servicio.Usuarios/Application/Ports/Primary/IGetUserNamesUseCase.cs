namespace Libreria.Servicio.Usuarios.Application.Ports.Primary;

public interface IGetUserNamesUseCase
{
    Task<IReadOnlyDictionary<int, string>> ExecuteAsync(IEnumerable<int> userIds);
}
