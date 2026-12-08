namespace Libreria.Servicio.Productos.Domain.Entities;

/// <summary>
/// Registro de una modificación de stock originada
/// por una venta o su anulación.
/// Se persiste en la misma transacción que el producto.
/// </summary>
public sealed class MovimientoStock
{
    public string Id { get; init; } = string.Empty;

    public int VentaId { get; init; }

    public string ProductoId { get; init; } = string.Empty;

    public int Cantidad { get; init; }

    public TipoMovimientoStock Tipo { get; init; }

    public int UsuarioId { get; init; }

    public DateTime Fecha { get; init; }

    public Guid MessageId { get; init; }
}
