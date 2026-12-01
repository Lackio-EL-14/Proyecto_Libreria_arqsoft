using Libreria.Servicio.Usuarios.Domain.Entities;
using Libreria.Servicio.Usuarios.Application.DTOs.Users;

namespace Libreria.Servicio.Usuarios.Application.Ports.Secondary;

/// <summary>
/// Puerto secundario de persistencia de usuarios. Todo se busca por el Id puro del usuario
/// (<c>UsuarioId</c>, el del claim <c>usuario_id</c>); el <c>KeycloakId</c> solo vincula con Keycloak.
/// </summary>
public interface IUserRepository
{
    /// <summary>Usuario no dado de baja (Activo o Pendiente) y con rol activo.</summary>
    Task<bool> IsSessionActiveAsync(int userId);

    Task<IReadOnlyDictionary<int, string>> GetFullNamesByIdsAsync(
        IReadOnlyCollection<int> userIds);

    /// <summary>
    /// Transitorio (hasta US-173, US-174 y US-175): nombres por <c>KeycloakId</c> para la auditoría que
    /// Clientes, Proveedores y Productos todavía guardan con el <c>sub</c> del token.
    /// </summary>
    Task<IReadOnlyDictionary<Guid, string>> GetFullNamesByKeycloakIdsAsync(
        IReadOnlyCollection<Guid> keycloakIds);

    Task<bool> UsernameExistsAsync(string username);

    /// <summary>Administrador activo con rol activo.</summary>
    Task<bool> IsActiveAdministratorAsync(int userId);

    Task<IReadOnlyList<UserListItemDto>> GetListAsync(
        string? status = null);

    Task<bool> EmailExistsAsync(string email);

    Task<int?> GetActiveRoleIdByNameAsync(string roleName);

    Task<IReadOnlyList<string>> GetActiveRoleNamesAsync();

    /// <summary>Inserta el usuario «Pendiente» y devuelve su Id puro (<c>UsuarioId</c>).</summary>
    Task<int> CreatePendingAsync(User user);

    Task<IReadOnlyList<UserDeactivationData>>
    GetUsersForDeactivationAsync();

    Task<bool> DeactivateAsync(
        int userId,
        int modifiedByUserId);

    /// <summary>Usuarios que siguen «Pendiente» (no cambiaron su contraseña temporal) y tienen cuenta en Keycloak.</summary>
    Task<IReadOnlyList<UsuarioPendiente>> GetPendingUsersAsync();

    /// <summary>
    /// Pendiente → Activo cuando el usuario ya cambió su contraseña temporal en Keycloak.
    /// La bitácora registra al propio usuario como autor del cambio.
    /// </summary>
    Task<bool> ActivatePendingAsync(int userId);

    /// <summary>Bitácora del cambio de contraseña (US-129): autor y fecha; si estaba Pendiente, pasa a Activo.</summary>
    Task<bool> RegisterPasswordChangeAsync(int userId);
}
