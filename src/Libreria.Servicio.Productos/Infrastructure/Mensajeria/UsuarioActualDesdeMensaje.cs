namespace Libreria.Servicio.Productos.Infrastructure.Mensajeria;

/// <summary>
/// Usuario de la saga: dentro del <i>scope</i> de un mensaje, es quien inició la operación (<c>usuarioId</c> y
/// <c>nombreUsuario</c> del evento). Así lo que hace la saga (descontar o restaurar stock) queda en la
/// bitácora con el Id puro del MS Usuarios, igual que una petición HTTP.
/// </summary>
/// <remarks>
/// <b>Pendiente de US-175 (Josue):</b> el puerto <c>IUsuarioActual</c> de Productos todavía usa el <c>sub</c>
/// (<c>Guid?</c>). Cuando pase a <c>int?</c>, esta clase implementa <c>IUsuarioActual</c> y en <c>Program.cs</c>
/// se registra igual que en Ventas: si hay mensaje en el scope (<see cref="ContextoMensaje.HayMensaje"/>), este
/// adaptador; si no, el del token (ver docs/avisos/US-144.md).
/// </remarks>
public sealed class UsuarioActualDesdeMensaje(ContextoMensaje contexto)
{
    public int? UsuarioId => contexto.Actual?.UsuarioId;

    public string? NombreUsuario => contexto.Actual?.NombreUsuario is { Length: > 0 } nombre ? nombre : null;

    public string? Iniciales => NombreUsuario is null ? null
        : new string(NombreUsuario.Split([' ', '.', '_', '-'], StringSplitOptions.RemoveEmptyEntries)
            .Take(2).Select(parte => char.ToUpperInvariant(parte[0])).ToArray());
}
