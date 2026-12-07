using Libreria.Client.DTOs.Common;
using Libreria.Client.DTOs.Productos;

namespace Libreria.Client.Services.Auditoria;

/// <summary>Traduce los Ids de la bitácora a nombres de usuario para mostrarlos en las páginas.</summary>
public interface IAuditoriaService
{
    /// <summary>Bitácora con el Id puro del usuario en el MS Usuarios (US-172).</summary>
    Task<AuditoriaRegistroDto> ObtenerAsync(
        int? usuarioCreacionId,
        DateTime? fechaCreacion,
        int? usuarioModificacionId,
        DateTime? fechaModificacion,
        CancellationToken cancellationToken = default);

    /// <summary>Reemplaza el Id de «Registrado por» del histórico de costos (Id puro del MS Usuarios) por el nombre.</summary>
    Task<IReadOnlyList<HistoricoCostoDto>> ResolverUsuariosHistoricoAsync(
        IReadOnlyList<HistoricoCostoDto> historial,
        CancellationToken cancellationToken = default);
}
