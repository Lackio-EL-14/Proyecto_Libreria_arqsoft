using Libreria.Servicio.Usuarios.Domain.Constants;

namespace Libreria.Servicio.Usuarios.Domain.Entities;

public class User
{
    /// <summary>Id puro del usuario: el que viaja en el claim <c>usuario_id</c> y guarda toda la bitácora.</summary>
    public int Id { get; set; }

    /// <summary>
    /// Id del usuario en Keycloak (el <c>sub</c> del token): vínculo interno con el proveedor de identidad.
    /// No se expone como Id ni se usa para auditar. Null hasta darlo de alta allí (US-130).
    /// </summary>
    public Guid? KeycloakId { get; set; }

    public string FirstName { get; set; } = string.Empty;

    public string LastName { get; set; } = string.Empty;

    public string? MaternalLastName { get; set; }

    public string Email { get; set; } = string.Empty;

    public string Username { get; set; } = string.Empty;

    public string FullName { get; set; } = string.Empty;

    public int RoleId { get; set; }

    public Role Role { get; set; } = new();

    public string Status { get; set; } = UserStatuses.Pending;

    public DateTime CreatedAt { get; set; }

    public DateTime? ModifiedAt { get; set; }

    /// <summary>Bitácora: Id del usuario (MS Usuarios) que lo creó.</summary>
    public int? CreatedByUserId { get; set; }

    /// <summary>Bitácora: Id del usuario (MS Usuarios) que hizo la última modificación.</summary>
    public int? ModifiedByUserId { get; set; }
}