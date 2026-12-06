namespace Libreria.Servicio.Ventas.Application.Models.Ventas;

/// <summary>Proyección de una fila del listado de ventas.</summary>
public sealed record VentaResumen(
    int Id,
    DateTime FechaCreacion,
    int ClienteId,
    string ClienteCiNit,
    string ClienteRazonSocial,
    decimal Total,
    string Estado,
    string VendedorIniciales);
