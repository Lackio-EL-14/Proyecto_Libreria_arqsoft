namespace Libreria.Servicio.Ventas.Application.Models.Mensajeria.Eventos;

// Eventos de la saga tal como los define docs/contratos/eventos.md (§3 y §4). Se serializan en camelCase.
// Cambiar un campo es cambiar el contrato: se avisa al equipo antes del PR.

/// <summary>Routing keys de la saga (docs/contratos/eventos.md, §4).</summary>
public static class RoutingKeysSaga
{
    public const string VentaRegistrada = "venta.registrada";
    public const string StockDescontado = "stock.descontado";
    public const string StockRechazado = "stock.rechazado";
    public const string VentaAnulacionSolicitada = "venta.anulacion_solicitada";
    public const string StockRestaurado = "stock.restaurado";
    public const string StockRestauracionFallida = "stock.restauracion_fallida";
    public const string VentaCompletada = "venta.completada";
}

/// <summary>
/// Campos comunes a todos los eventos. <see cref="UsuarioId"/> es el Id puro, en el MS Usuarios, de quien
/// inició la operación: el consumidor lo usa para su bitácora.
/// </summary>
public abstract record EventoSaga(
    Guid MessageId,
    int VentaId,
    int UsuarioId,
    string NombreUsuario,
    DateTime FechaUtc);

/// <summary>Una línea de la venta: <see cref="ProductoId"/> es el _id de Mongo (24 hexadecimales).</summary>
public sealed record LineaEvento(string ProductoId, int Cantidad);

// ---- Publica Ventas ----

/// <summary><c>venta.registrada</c>: Productos descuenta el stock de todas las líneas o de ninguna.</summary>
public sealed record VentaRegistrada(
    Guid MessageId, int VentaId, int UsuarioId, string NombreUsuario, DateTime FechaUtc,
    IReadOnlyList<LineaEvento> Lineas)
    : EventoSaga(MessageId, VentaId, UsuarioId, NombreUsuario, FechaUtc);

/// <summary><c>venta.anulacion_solicitada</c>: Productos restaura el stock de todas las líneas.</summary>
public sealed record VentaAnulacionSolicitada(
    Guid MessageId, int VentaId, int UsuarioId, string NombreUsuario, DateTime FechaUtc,
    IReadOnlyList<LineaEvento> Lineas)
    : EventoSaga(MessageId, VentaId, UsuarioId, NombreUsuario, FechaUtc);

/// <summary><c>venta.completada</c>: Reportes puede preparar el comprobante (opcional).</summary>
public sealed record VentaCompletada(
    Guid MessageId, int VentaId, int UsuarioId, string NombreUsuario, DateTime FechaUtc,
    decimal Total, int ClienteId)
    : EventoSaga(MessageId, VentaId, UsuarioId, NombreUsuario, FechaUtc);

// ---- Publica Productos (Ventas los lee con MensajeSaga.Leer<T>()) ----

/// <summary><c>stock.descontado</c>: la venta pasa a Completada.</summary>
public sealed record StockDescontado(
    Guid MessageId, int VentaId, int UsuarioId, string NombreUsuario, DateTime FechaUtc)
    : EventoSaga(MessageId, VentaId, UsuarioId, NombreUsuario, FechaUtc);

/// <summary><c>stock.rechazado</c>: la venta pasa a Rechazada con el motivo.</summary>
public sealed record StockRechazado(
    Guid MessageId, int VentaId, int UsuarioId, string NombreUsuario, DateTime FechaUtc,
    string Motivo, IReadOnlyList<string> ProductosConProblema)
    : EventoSaga(MessageId, VentaId, UsuarioId, NombreUsuario, FechaUtc);

/// <summary><c>stock.restaurado</c>: la venta pasa a Anulada.</summary>
public sealed record StockRestaurado(
    Guid MessageId, int VentaId, int UsuarioId, string NombreUsuario, DateTime FechaUtc)
    : EventoSaga(MessageId, VentaId, UsuarioId, NombreUsuario, FechaUtc);

/// <summary><c>stock.restauracion_fallida</c>: la venta vuelve a Completada con el motivo.</summary>
public sealed record StockRestauracionFallida(
    Guid MessageId, int VentaId, int UsuarioId, string NombreUsuario, DateTime FechaUtc,
    string Motivo, IReadOnlyList<string> ProductosConProblema)
    : EventoSaga(MessageId, VentaId, UsuarioId, NombreUsuario, FechaUtc);
