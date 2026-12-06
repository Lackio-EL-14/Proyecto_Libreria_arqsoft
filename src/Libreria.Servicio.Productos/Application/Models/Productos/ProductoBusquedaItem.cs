namespace Libreria.Servicio.Productos.Application.Models.Productos;

public sealed record ProductoBusquedaItem(
    string Id,
    string Nombre,
    string? DescripcionEspecifica,
    decimal PrecioVenta,
    int Stock);
