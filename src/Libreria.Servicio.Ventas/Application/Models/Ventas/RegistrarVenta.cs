namespace Libreria.Servicio.Ventas.Application.Models.Ventas;

/// <summary>Datos que el Front envía para iniciar una venta; precios y copias se obtienen en el backend.</summary>
public sealed record RegistrarVentaInput(
    Guid SolicitudId,
    int ClienteId,
    IReadOnlyList<LineaVentaInput>? Lineas);

public sealed record LineaVentaInput(string? ProductoId, int Cantidad);

public sealed record VentaRegistroIniciado(int Id, string Estado);

public sealed record VentaEstado(int Id, string Estado, string? Motivo);
