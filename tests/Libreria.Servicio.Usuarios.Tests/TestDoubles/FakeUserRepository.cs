using Libreria.Servicio.Usuarios.Application.Ports.Secondary;
using Libreria.Servicio.Usuarios.Domain.Entities;
using Libreria.Servicio.Usuarios.Application.DTOs.Users;

namespace Libreria.Servicio.Usuarios.Tests.TestDoubles;

public sealed class FakeUserRepository : IUserRepository
{
    public bool SessionActive { get; set; }

    public bool IsActiveAdministrator { get; set; }

    public int? LastAdministratorCheckUserId { get; private set; }

    public List<UserListItemDto> UserList { get; } = [];

    public string? LastListStatus { get; private set; }

    public Dictionary<int, string> Names { get; } = new();

    /// <summary>Transitorio: nombres por KeycloakId (sub).</summary>
    public Dictionary<Guid, string> KeycloakNames { get; } = new();

    public bool EmailExists { get; set; }

    public Dictionary<string, int> ActiveRoles { get; } =
        new(StringComparer.OrdinalIgnoreCase);

    public User? CreatedUser { get; private set; }

    /// <summary>Id que devuelve el próximo alta (los semilla son 1 y 2).</summary>
    public int NextUserId { get; set; } = 10;

    public List<UserDeactivationData> UsersForDeactivation { get; } = [];

    public bool DeactivateResult { get; set; } = true;

    public int? DeactivatedUserId { get; private set; }

    public int? DeactivatedByUserId { get; private set; }

    public HashSet<string> ExistingUsernames { get; } =
        new(StringComparer.OrdinalIgnoreCase);

    public int? LastSessionUserId { get; private set; }

    public Task<bool> IsSessionActiveAsync(int userId)
    {
        LastSessionUserId = userId;
        return Task.FromResult(SessionActive);
    }

    public Task<IReadOnlyDictionary<int, string>> GetFullNamesByIdsAsync(
        IReadOnlyCollection<int> userIds)
    {
        IReadOnlyDictionary<int, string> result = Names
            .Where(pair => userIds.Contains(pair.Key))
            .ToDictionary(
                pair => pair.Key,
                pair => pair.Value);

        return Task.FromResult(result);
    }

    public Task<IReadOnlyDictionary<Guid, string>> GetFullNamesByKeycloakIdsAsync(
        IReadOnlyCollection<Guid> keycloakIds)
    {
        IReadOnlyDictionary<Guid, string> result = KeycloakNames
            .Where(pair => keycloakIds.Contains(pair.Key))
            .ToDictionary(pair => pair.Key, pair => pair.Value);
        return Task.FromResult(result);
    }

    public Task<bool> UsernameExistsAsync(string username)
    {
        return Task.FromResult(
            ExistingUsernames.Contains(username));
    }

    public Task<bool> IsActiveAdministratorAsync(int userId)
    {
        LastAdministratorCheckUserId = userId;
        return Task.FromResult(IsActiveAdministrator);
    }

    public Task<IReadOnlyList<UserListItemDto>> GetListAsync(
        string? status = null)
    {
        LastListStatus = status;

        IReadOnlyList<UserListItemDto> result = UserList
            .Where(user => status is null || user.Status == status)
            .ToList();

        return Task.FromResult(result);
    }

    public Task<bool> EmailExistsAsync(string email)
    {
        return Task.FromResult(EmailExists);
    }

    public Task<int?> GetActiveRoleIdByNameAsync(
        string roleName)
    {
        return Task.FromResult(
            ActiveRoles.TryGetValue(roleName, out var roleId)
                ? (int?)roleId
                : null);
    }

    public Task<IReadOnlyList<string>>
        GetActiveRoleNamesAsync()
    {
        IReadOnlyList<string> roles =
            ActiveRoles.Keys
                .OrderBy(role => role)
                .ToArray();

        return Task.FromResult(roles);
    }

    public Task<int> CreatePendingAsync(User user)
    {
        CreatedUser = user;
        return Task.FromResult(NextUserId);
    }

    public Task<IReadOnlyList<UserDeactivationData>>
        GetUsersForDeactivationAsync()
    {
        return Task.FromResult<IReadOnlyList<UserDeactivationData>>(
            UsersForDeactivation);
    }

    public Task<bool> DeactivateAsync(
        int userId,
        int modifiedByUserId)
    {
        DeactivatedUserId = userId;
        DeactivatedByUserId = modifiedByUserId;

        return Task.FromResult(DeactivateResult);
    }

    /// <summary>Id puro → KeycloakId (sub) de los usuarios que tienen cuenta en Keycloak.</summary>
    public Dictionary<int, Guid> KeycloakIdByUserId { get; } = new();

    public List<int> ActivatedUserIds { get; } = [];

    public List<int> PasswordChangesRegistered { get; } = [];

    public Task<IReadOnlyList<UsuarioPendiente>> GetPendingUsersAsync()
    {
        IReadOnlyList<UsuarioPendiente> pending = KeycloakIdByUserId
            .Where(pair => UserList.Any(user => user.Id == pair.Key && user.Status == "Pendiente"))
            .Select(pair => new UsuarioPendiente(pair.Key, pair.Value))
            .ToList();

        return Task.FromResult(pending);
    }

    public Task<bool> ActivatePendingAsync(int userId)
    {
        var index = UserList.FindIndex(user => user.Id == userId && user.Status == "Pendiente");
        if (index < 0)
        {
            return Task.FromResult(false);
        }

        UserList[index] = UserList[index] with { Status = "Activo" };
        ActivatedUserIds.Add(userId);
        return Task.FromResult(true);
    }

    public Task<bool> RegisterPasswordChangeAsync(int userId)
    {
        PasswordChangesRegistered.Add(userId);
        return Task.FromResult(true);
    }
}
