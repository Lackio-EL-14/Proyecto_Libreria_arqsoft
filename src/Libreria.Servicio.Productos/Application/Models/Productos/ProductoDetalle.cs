namespace Libreria.Servicio.Productos.Application.Models.Productos;

public sealed record ProductoDetalle(
    string Id,
    string Nombre,
    string? DescripcionEspecifica,
    bool EsPerecedero,
    DateTime? FechaVencimiento,
    int Stock,
    decimal PrecioVenta,
    decimal CostoAdquisicionActual,
    string CategoriaId,
    string Categoria,
    string MarcaId,
    string Marca,
    int UsuarioCreacionId,
    DateTime FechaCreacion,
    int? UsuarioModificacionId,
    DateTime? FechaModificacion);