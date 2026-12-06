using Libreria.Servicio.Ventas.Application.Ports.Secondary;

namespace Libreria.Servicio.Ventas.Infrastructure.Mensajeria;

/// <summary>
/// Adaptador de <see cref="IUsuarioActual"/> para la saga: dentro del <i>scope</i> de un mensaje, el
/// usuario es quien inició la operación (<c>usuarioId</c> y <c>nombreUsuario</c> del evento). Así lo que
/// hace la saga queda en la bitácora con el Id puro del MS Usuarios, igual que una petición HTTP.
/// </summary>
public sealed class UsuarioActualDesdeMensaje(ContextoMensaje contexto) : IUsuarioActual
{
    public int? UsuarioId => contexto.Actual?.UsuarioId;

    public string? NombreUsuario => contexto.Actual?.NombreUsuario is { Length: > 0 } nombre ? nombre : null;

    public string? Iniciales => NombreUsuario is null ? null
        : new string(NombreUsuario.Split([' ', '.', '_', '-'], StringSplitOptions.RemoveEmptyEntries)
            .Take(2).Select(parte => char.ToUpperInvariant(parte[0])).ToArray());
}
