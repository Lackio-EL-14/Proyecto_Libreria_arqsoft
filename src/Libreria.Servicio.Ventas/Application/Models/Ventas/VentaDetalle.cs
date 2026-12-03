namespace Libreria.Servicio.Ventas.Application.Models.Ventas;

public sealed record VentaDetalle(
    int Id,
    DateTime FechaCreacion,
    int ClienteId,
    string ClienteCiNit,
    string ClienteRazonSocial,
    decimal Total,
    string Estado,
    string VendedorIniciales,
    string? MotivoRechazo,
    DateTime? FechaAnulacion,
    string? MotivoAnulacion,
    int? UsuarioAnulacionId,
    int UsuarioCreacionId,
    DateTime? FechaModificacion,
    int? UsuarioModificacionId,
    decimal? Ganancia,
    IReadOnlyList<DetalleVentaConsulta> Lineas,
    IReadOnlyList<HistorialEstadoVentaConsulta> Historial);

public sealed record DetalleVentaConsulta(
    int Id,
    string ProductoId,
    string ProductoNombre,
    int Cantidad,
    decimal PrecioUnitario,
    decimal Importe,
    decimal? Ganancia);

public sealed record HistorialEstadoVentaConsulta(
    string? EstadoAnterior,
    string EstadoNuevo,
    string? Motivo,
    int UsuarioId,
    DateTime Fecha);
