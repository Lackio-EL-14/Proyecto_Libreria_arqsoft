namespace Libreria.Servicio.Productos.Application.Mensajeria;

/// <summary>
/// Evento listo para publicar en <c>saga.exchange</c>: lo arma el Outbox (US-145) a partir de la fila
/// guardada en la misma transacción de Mongo que el cambio de stock.
/// </summary>
/// <param name="MessageId">El mismo GUID del campo <c>messageId</c> del cuerpo.</param>
/// <param name="RoutingKey">Por ejemplo, <c>venta.registrada</c>.</param>
/// <param name="ContenidoJson">Cuerpo en camelCase (docs/contratos/eventos.md).</param>
public sealed record MensajeSalida(Guid MessageId, string RoutingKey, string ContenidoJson);
