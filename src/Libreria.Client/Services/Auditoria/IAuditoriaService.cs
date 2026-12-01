using Libreria.Client.DTOs.Common;
using Libreria.Client.DTOs.Productos;

namespace Libreria.Client.Services.Auditoria;

/// <summary>Traduce los Ids de la bitácora a nombres de usuario para mostrarlos en las páginas.</summary>
public interface IAuditoriaService
{
    /// <summary>
    /// Bitácora con el Id puro del usuario en el MS Usuarios (US-172): es la forma vigente.
    /// </summary>
    Task<AuditoriaRegistroDto> ObtenerAsync(
        int? usuarioCreacionId,
        DateTime? fechaCreacion,
        int? usuarioModificacionId,
        DateTime? fechaModificacion,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Transitorio hasta US-173, US-174 y US-175: Clientes, Proveedores y Productos todavía guardan el
    /// <c>sub</c> de Keycloak (GUID). Al migrar cada MS, su página pasa a la sobrecarga con <c>int</c>.
    /// </summary>
    Task<AuditoriaRegistroDto> ObtenerAsync(
        Guid? usuarioCreacionId,
        DateTime? fechaCreacion,
        Guid? usuarioModificacionId,
        DateTime? fechaModificacion,
        CancellationToken cancellationToken = default);

    /// <summary>Reemplaza el Id de «Registrado por» del histórico de costos (entero o, transitorio, GUID) por el nombre.</summary>
    Task<IReadOnlyList<HistoricoCostoDto>> ResolverUsuariosHistoricoAsync(
        IReadOnlyList<HistoricoCostoDto> historial,
        CancellationToken cancellationToken = default);
}
