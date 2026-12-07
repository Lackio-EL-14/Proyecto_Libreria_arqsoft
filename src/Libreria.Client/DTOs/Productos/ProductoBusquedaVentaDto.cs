namespace Libreria.Client.DTOs.Productos;

// Contrato de GET api/productos/buscar (US-155).
public sealed record ProductoBusquedaVentaDto(
    string Id, string Nombre, string? DescripcionEspecifica, decimal PrecioVenta, int Stock);
