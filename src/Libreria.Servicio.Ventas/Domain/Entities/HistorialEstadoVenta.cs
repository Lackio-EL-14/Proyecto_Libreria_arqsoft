namespace Libreria.Servicio.Ventas.Domain.Entities;

/// <summary>Entrada de bitácora producida por una transición de la saga.</summary>
public sealed class HistorialEstadoVenta
{
    internal HistorialEstadoVenta(
        EstadoVenta? estadoAnterior,
        EstadoVenta estadoNuevo,
        string? motivo,
        int usuarioId,
        DateTime fecha,
        Guid? messageId)
    {
        EstadoAnterior = estadoAnterior;
        EstadoNuevo = estadoNuevo;
        Motivo = motivo;
        UsuarioId = usuarioId;
        Fecha = fecha;
        MessageId = messageId;
    }

    public int HistorialEstadoVentaId { get; internal set; }
    public int VentaId { get; internal set; }
    public EstadoVenta? EstadoAnterior { get; }
    public EstadoVenta EstadoNuevo { get; }
    public string? Motivo { get; }
    public int UsuarioId { get; }
    public DateTime Fecha { get; }
    public Guid? MessageId { get; }
}
