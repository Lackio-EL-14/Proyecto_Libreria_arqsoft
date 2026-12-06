using RabbitMQ.Client;

namespace Libreria.Servicio.Productos.Infrastructure.Mensajeria;

/// <summary>
/// Nombres y declaración de la topología de la saga (docs/contratos/eventos.md, §1). Las declaraciones
/// son idempotentes: Ventas y Productos las hacen al arrancar y RabbitMQ no duplica nada.
/// </summary>
public static class TopologiaSaga
{
    public const string ExchangePorDefecto = "saga.exchange";

    /// <summary>Exchange <i>fanout</i> al que RabbitMQ manda los mensajes rechazados de cualquier cola de la saga.</summary>
    public const string ExchangeMensajesMuertos = "saga.dlx";

    public const string ColaMensajesMuertos = "saga.dlq";

    /// <summary>Cabecera con la cantidad de reintentos de un mensaje (ausente en el primer envío).</summary>
    public const string CabeceraIntentos = "x-intentos";

    /// <summary>Intentos en total antes de mandar un mensaje a <see cref="ColaMensajesMuertos"/>.</summary>
    public const int MaximoIntentos = 3;

    /// <summary>Declara el exchange de la saga, el de mensajes muertos y <c>saga.dlq</c>.</summary>
    public static void DeclararExchanges(IModel canal, string exchange)
    {
        canal.ExchangeDeclare(exchange, ExchangeType.Topic, durable: true, autoDelete: false);
        canal.ExchangeDeclare(ExchangeMensajesMuertos, ExchangeType.Fanout, durable: true, autoDelete: false);
        canal.QueueDeclare(ColaMensajesMuertos, durable: true, exclusive: false, autoDelete: false);
        canal.QueueBind(ColaMensajesMuertos, ExchangeMensajesMuertos, routingKey: string.Empty);
    }

    /// <summary>Declara la cola del servicio (durable, con <c>saga.dlx</c> como exchange de mensajes muertos) y sus bindings.</summary>
    public static void DeclararCola(IModel canal, string exchange, string cola, IEnumerable<string> routingKeys)
    {
        canal.QueueDeclare(
            cola,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: new Dictionary<string, object> { ["x-dead-letter-exchange"] = ExchangeMensajesMuertos });

        foreach (var routingKey in routingKeys)
        {
            canal.QueueBind(cola, exchange, routingKey);
        }
    }
}
