using Libreria.Servicio.Ventas.Domain;

namespace Libreria.Servicio.Ventas.Application.Ports.Secondary;

/// <summary>
/// Unidad de trabajo (US-145): todo lo que se haga dentro de <see cref="EjecutarAsync{TResultado}"/> (venta,
/// detalle, historial y el evento en el Outbox) va en <b>una sola transacción</b>. Los casos de uso no
/// conocen SQL: la infraestructura decide cómo se comparte la conexión.
/// </summary>
public interface IUnidadDeTrabajo
{
    /// <summary>
    /// Abre la transacción, ejecuta la operación y hace <i>commit</i> si devuelve un <see cref="Result"/>
    /// exitoso; si devuelve un error o lanza, hace <i>rollback</i>. Si ya hay una transacción abierta en este
    /// <i>scope</i>, la operación participa de ella.
    /// </summary>
    Task<TResultado> EjecutarAsync<TResultado>(
        Func<CancellationToken, Task<TResultado>> operacion,
        CancellationToken cancellationToken = default)
        where TResultado : Result;
}
