namespace Libreria.Servicio.Productos.Application.Models.Productos;

public sealed record ProductoListItem(
    string Id,
    string Nombre,
    int Stock,
    decimal PrecioVenta,
    decimal CostoAdquisicionActual,
    string CategoriaId,
    string Categoria,
    string MarcaId,
    string Marca,
    bool EsPerecedero,
    bool Estado);