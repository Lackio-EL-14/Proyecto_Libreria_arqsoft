namespace Libreria.Servicio.Productos.Application.Models.Marcas;

public sealed record MarcaItem(
    string Id,
    string Nombre,
    string? Descripcion,
    string PaisOrigen,
    string? SitioWeb,
    bool Estado,
    int UsuarioCreacionId,
    DateTime FechaCreacion,
    int? UsuarioModificacionId,
    DateTime? FechaModificacion,
    bool TieneProductosActivos);