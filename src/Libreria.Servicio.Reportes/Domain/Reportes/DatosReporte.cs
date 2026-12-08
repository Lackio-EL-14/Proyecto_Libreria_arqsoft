namespace Libreria.Servicio.Reportes.Domain.Reportes;

// DTOs de lectura alineados con docs/contratos/rest-por-servicio.md.
public sealed record ComprobanteReporte(
    int Id, DateTime Fecha, string ClienteCiNit, string ClienteRazonSocial,
    string VendedorIniciales, string Estado, decimal Total,
    IReadOnlyList<LineaComprobanteReporte> Lineas);

public sealed record LineaComprobanteReporte(
    int Cantidad, string Descripcion, decimal PrecioUnitario, decimal Importe);

public sealed record VentaReporte(
    int Id, DateTime FechaCreacion, int ClienteId, string ClienteCiNit,
    string ClienteRazonSocial, decimal Total, string Estado, string VendedorIniciales);

public sealed record ClienteReporte(int Id, string CiNit, string RazonSocial);

public sealed record ProductoReporte(string Id, string Nombre, string? Categoria);
public sealed record VentasPorClienteReporte(int ClienteId, string Cliente, decimal Monto);
public sealed record VentaDetalleReporte(int Id, string Estado, IReadOnlyList<LineaVentaDetalleReporte> Lineas);
public sealed record LineaVentaDetalleReporte(string ProductoId, decimal Importe);
public sealed record VentasPorCategoriaReporte(string Categoria, decimal Monto);

public sealed record DocumentoReporte(
    string Titulo,
    string Usuario,
    DateTimeOffset GeneradoEn,
    IReadOnlyList<string> Columnas,
    IReadOnlyList<IReadOnlyList<object?>> Filas,
    IReadOnlyList<string>? Resumen = null,
    IReadOnlyList<string>? Encabezado = null);
