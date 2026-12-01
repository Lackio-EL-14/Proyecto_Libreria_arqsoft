using Libreria.Servicio.Ventas.Application.Models.Mensajeria;

namespace Libreria.Servicio.Ventas.Application.Ports.Secondary;

/// <summary>
/// Puerto secundario de publicación de eventos de la saga. Lo usa solo el <c>PublicadorOutbox</c>
/// (US-145): ningún caso de uso publica directo, guarda el evento en el Outbox en su transacción.
/// </summary>
public interface IEventPublisher
{
    /// <summary>Publica el evento como mensaje persistente y espera la confirmación del broker.</summary>
    Task PublicarAsync(MensajeSalida mensaje, CancellationToken cancellationToken = default);
}
