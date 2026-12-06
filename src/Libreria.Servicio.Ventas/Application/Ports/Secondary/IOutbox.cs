using Libreria.Servicio.Ventas.Application.Models.Mensajeria;

namespace Libreria.Servicio.Ventas.Application.Ports.Secondary;

/// <summary>
/// Patrón <b>Outbox</b> (US-145): el evento se guarda en la <b>misma transacción</b> que el cambio de la venta
/// y el <c>PublicadorOutbox</c> lo publica después. Nunca queda una venta sin su evento ni un evento de una
/// venta que no se guardó.
/// </summary>
public interface IOutbox
{
    /// <summary>
    /// Guarda el evento como pendiente de publicar. Solo funciona dentro de
    /// <see cref="IUnidadDeTrabajo.EjecutarAsync{TResultado}"/>: fuera de una transacción lanza.
    /// </summary>
    Task GuardarAsync(MensajeSalida mensaje, CancellationToken cancellationToken = default);
}
