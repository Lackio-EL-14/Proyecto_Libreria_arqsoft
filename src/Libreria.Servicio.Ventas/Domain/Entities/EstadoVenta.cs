namespace Libreria.Servicio.Ventas.Domain.Entities;

/// <summary>Estados válidos de la venta dentro de la saga coreografiada.</summary>
public enum EstadoVenta
{
    Pendiente,
    Completada,
    Rechazada,
    Anulando,
    Anulada
}
