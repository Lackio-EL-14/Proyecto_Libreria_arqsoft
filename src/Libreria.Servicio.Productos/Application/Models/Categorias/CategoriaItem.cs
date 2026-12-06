namespace Libreria.Servicio.Productos.Application.Models.Categorias;

public sealed record CategoriaItem(
    string Id,
    string Codigo,
    string Nombre,
    string? Descripcion,
    string Ubicacion,
    bool Estado,
    int UsuarioCreacionId,
    DateTime FechaCreacion,
    int? UsuarioModificacionId,
    DateTime? FechaModificacion,
    bool TieneProductosActivos);