namespace Libreria.Servicio.Productos.Application.Models.Productos;

public sealed record ProductoParaVentaItem(
    string Id,
    string Nombre,
    decimal PrecioVenta,
    decimal CostoAdquisicion,
    int Stock,
    bool Estado);
