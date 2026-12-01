using System.Text.Json;
using Libreria.Servicio.Ventas.Application.Models.Mensajeria.Eventos;

namespace Libreria.Servicio.Ventas.Application.Models.Mensajeria;

/// <summary>
/// Evento listo para publicar en <c>saga.exchange</c>: lo guarda el caso de uso en el Outbox (US-145), en la
/// misma transacción que el cambio de la venta, y lo publica después el <c>PublicadorOutbox</c>.
/// </summary>
/// <param name="MessageId">El mismo GUID del campo <c>messageId</c> del cuerpo.</param>
/// <param name="RoutingKey">Por ejemplo, <c>venta.registrada</c>.</param>
/// <param name="ContenidoJson">Cuerpo en camelCase (docs/contratos/eventos.md).</param>
public sealed record MensajeSalida(Guid MessageId, string RoutingKey, string ContenidoJson)
{
    private static readonly JsonSerializerOptions OpcionesJson = new(JsonSerializerDefaults.Web);

    /// <summary>Arma el mensaje a partir de un evento del contrato (camelCase, con todos sus campos).</summary>
    public static MensajeSalida Crear(string routingKey, EventoSaga evento)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(routingKey);
        ArgumentNullException.ThrowIfNull(evento);

        if (evento.MessageId == Guid.Empty)
        {
            throw new ArgumentException("El evento necesita un MessageId.", nameof(evento));
        }

        // Se serializa con el tipo real: así salen también los campos propios (lineas, motivo…).
        var contenido = JsonSerializer.Serialize(evento, evento.GetType(), OpcionesJson);
        return new MensajeSalida(evento.MessageId, routingKey, contenido);
    }
}
