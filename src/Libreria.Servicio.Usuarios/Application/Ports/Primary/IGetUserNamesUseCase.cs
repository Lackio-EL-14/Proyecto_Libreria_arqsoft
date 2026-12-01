namespace Libreria.Servicio.Usuarios.Application.Ports.Primary;

public interface IGetUserNamesUseCase
{
    Task<IReadOnlyDictionary<int, string>> ExecuteAsync(IEnumerable<int> userIds);

    /// <summary>Transitorio hasta US-173, US-174 y US-175: nombres por <c>KeycloakId</c> (auditoría con el <c>sub</c>).</summary>
    Task<IReadOnlyDictionary<Guid, string>> ExecuteAsync(IEnumerable<Guid> keycloakIds);
}
