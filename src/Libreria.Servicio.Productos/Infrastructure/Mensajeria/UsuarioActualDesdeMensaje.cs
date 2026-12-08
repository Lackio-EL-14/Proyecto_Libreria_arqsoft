using Libreria.Servicio.Productos.Application.Abstractions;

namespace Libreria.Servicio.Productos.Infrastructure.Mensajeria;

/// <summary>
/// Usuario de la saga: dentro del scope de un mensaje,
/// identifica a quien inició la operación mediante los
/// datos del evento.
/// </summary>
public sealed class UsuarioActualDesdeMensaje(
    ContextoMensaje contexto) : IUsuarioActual
{
    public int? UsuarioId => contexto.Actual?.UsuarioId;

    public string? NombreUsuario =>
        contexto.Actual?.NombreUsuario is
            { Length: > 0 } nombre ? nombre : null;

    public string? Iniciales => NombreUsuario is null ? null
        : new string(NombreUsuario
            .Split([' ', '.', '_', '-'],
                StringSplitOptions.RemoveEmptyEntries)
            .Take(2)
            .Select(parte => char.ToUpperInvariant(parte[0]))
            .ToArray());
}
