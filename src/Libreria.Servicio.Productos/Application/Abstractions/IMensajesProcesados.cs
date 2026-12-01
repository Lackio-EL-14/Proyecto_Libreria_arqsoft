namespace Libreria.Servicio.Productos.Application.Abstractions;

/// <summary>
/// Patrón <b>idempotencia</b> del consumidor (US-146): el <c>MessageId</c> de cada mensaje procesado se guarda
/// (clave única) en la <b>misma transacción</b> que el cambio que provocó. Un duplicado (RabbitMQ lo volvió a
/// entregar, o el Outbox lo volvió a publicar) se reconoce aquí y no se procesa dos veces.
/// </summary>
public interface IMensajesProcesados
{
    /// <summary>
    /// Registra el mensaje dentro de la unidad de trabajo en curso. Devuelve <c>false</c> si ya estaba
    /// registrado (es un duplicado). Fuera de una unidad de trabajo lanza.
    /// </summary>
    Task<bool> RegistrarAsync(Guid messageId, string routingKey, CancellationToken cancellationToken = default);

    /// <summary>Deja listo el almacenamiento (índices) antes de consumir. Por defecto no hace nada.</summary>
    Task PrepararAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
}
