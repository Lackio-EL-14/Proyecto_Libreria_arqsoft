using System.Globalization;
using Libreria.Client.Adapters.Usuarios;
using Libreria.Client.DTOs.Common;
using Libreria.Client.DTOs.Productos;

namespace Libreria.Client.Services.Auditoria;

public sealed class AuditoriaService : IAuditoriaService
{
    private const string UsuarioNoDisponible = "Usuario no disponible";

    private readonly IUsuariosApi _usuariosClient;

    public AuditoriaService(IUsuariosApi usuariosClient)
    {
        _usuariosClient = usuariosClient;
    }

    public async Task<AuditoriaRegistroDto> ObtenerAsync(
        int? usuarioCreacionId,
        DateTime? fechaCreacion,
        int? usuarioModificacionId,
        DateTime? fechaModificacion,
        CancellationToken cancellationToken = default)
    {
        var ids = new[] { usuarioCreacionId, usuarioModificacionId }
            .Where(id => id.HasValue)
            .Select(id => id!.Value);

        var nombres = await _usuariosClient.ObtenerNombresAsync(ids, cancellationToken);

        return new AuditoriaRegistroDto(
            ResolverNombre(usuarioCreacionId, nombres),
            fechaCreacion,
            ResolverNombre(usuarioModificacionId, nombres),
            usuarioModificacionId.HasValue ? fechaModificacion : null);
    }

    public async Task<IReadOnlyList<HistoricoCostoDto>>
        ResolverUsuariosHistoricoAsync(
            IReadOnlyList<HistoricoCostoDto> historial,
            CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(historial);

        var enteros = historial
            .Select(item => LeerEntero(item.RegistradoPor))
            .Where(id => id.HasValue)
            .Select(id => id!.Value)
            .Distinct()
            .ToArray();

        var nombres = enteros.Length == 0
            ? new Dictionary<int, string>()
            : await _usuariosClient.ObtenerNombresAsync(enteros, cancellationToken);

        return historial
            .Select(item =>
            {
                if (LeerEntero(item.RegistradoPor) is int id)
                {
                    return item with { RegistradoPor = ResolverNombre(id, nombres) };
                }

                return item;
            })
            .ToList();
    }

    private static int? LeerEntero(string? valor) =>
        int.TryParse(valor, NumberStyles.None, CultureInfo.InvariantCulture, out var id) && id > 0 ? id : null;

    private static string? ResolverNombre<TId>(
        TId? usuarioId,
        IReadOnlyDictionary<TId, string> nombres)
        where TId : struct
    {
        if (!usuarioId.HasValue)
        {
            return null;
        }

        return nombres.TryGetValue(usuarioId.Value, out var nombre)
            ? nombre
            : UsuarioNoDisponible;
    }

    private static string ResolverNombre<TId>(
        TId usuarioId,
        IReadOnlyDictionary<TId, string> nombres)
        where TId : notnull =>
        nombres.TryGetValue(usuarioId, out var nombre) ? nombre : UsuarioNoDisponible;
}
