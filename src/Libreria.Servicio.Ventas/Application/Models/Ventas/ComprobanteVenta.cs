namespace Libreria.Servicio.Ventas.Application.Models.Ventas;

public sealed record ComprobanteVenta(
    int Id,
    DateTime Fecha,
    string ClienteCiNit,
    string ClienteRazonSocial,
    string VendedorIniciales,
    string Estado,
    decimal Total,
    IReadOnlyList<LineaComprobanteVenta> Lineas);

public sealed record LineaComprobanteVenta(
    int Cantidad,
    string Descripcion,
    decimal PrecioUnitario,
    decimal Importe);
