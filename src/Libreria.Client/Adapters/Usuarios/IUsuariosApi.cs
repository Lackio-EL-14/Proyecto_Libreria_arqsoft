using Libreria.Client.Clients.Common;
using Libreria.Client.DTOs.Usuarios;

namespace Libreria.Client.Adapters.Usuarios;

/// <summary>
/// Patrón Adapter (US-140), interfaz destino: el puente de la UI hacia el MS Usuarios
/// (ruta <c>api/usuarios</c> del gateway). Las páginas dependen solo de esta interfaz.
/// Si el MS no responde lanza <see cref="ServicioNoDisponibleException"/>; si rechaza la
/// solicitud lanza <see cref="ApiClientException"/> con el mensaje del <c>ProblemDetails</c>.
/// </summary>
public interface IUsuariosApi
{
    /// <summary>Si el usuario (por su Id puro, el claim <c>usuario_id</c>) sigue activo en el MS Usuarios.</summary>
    Task<bool> SesionActivaAsync(
        int usuarioId,
        CancellationToken cancellationToken = default);

    /// <summary>Bitácora: nombres de los usuarios por su Id puro (<c>GET api/usuarios/nombres?ids=1,2</c>).</summary>
    Task<IReadOnlyDictionary<int, string>> ObtenerNombresAsync(
        IEnumerable<int> usuarioIds,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Transitorio hasta US-173, US-174 y US-175: nombres por el <c>sub</c> de Keycloak, para la auditoría
    /// que Clientes, Proveedores y Productos todavía guardan con ese GUID.
    /// </summary>
    Task<IReadOnlyDictionary<Guid, string>> ObtenerNombresPorSubAsync(
        IEnumerable<Guid> subs,
        CancellationToken cancellationToken = default);

    /// <summary>Listado sin contraseñas; el MS filtra por estado y ordena (orden = nombre, usuario, correo, rol o estado).</summary>
    Task<IReadOnlyList<UserListItemDto>> ObtenerUsuariosAsync(
        string? estado = null,
        string? orden = null,
        bool descendente = false,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<string>> ObtenerRolesAsync(
        CancellationToken cancellationToken = default);

    Task<CreateUserResultDto?> CrearUsuarioAsync(
        CreateUserRequestDto request,
        CancellationToken cancellationToken = default);

    Task CambiarContrasenaAsync(
        ChangePasswordRequestDto request,
        CancellationToken cancellationToken = default);

    Task DarDeBajaUsuarioAsync(
        int usuarioId,
        CancellationToken cancellationToken = default);
}
