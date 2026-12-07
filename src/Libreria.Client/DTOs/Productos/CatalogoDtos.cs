namespace Libreria.Client.DTOs.Productos;

// DTOs propios del Front para el MS Productos.
// El Front no referencia el proyecto del servicio: solo conoce sus contratos JSON.

public record CategoriaDto(
    string Id,
    string Codigo,
    string Nombre,
    string? Descripcion,
    string Ubicacion,
    bool Estado,
    int? UsuarioCreacionId,
    DateTime FechaCreacion,
    int? UsuarioModificacionId,
    DateTime? FechaModificacion,
    bool TieneProductosActivos);

public record MarcaDto(
    string Id,
    string Nombre,
    string? Descripcion,
    string PaisOrigen,
    string? SitioWeb,
    bool Estado,
    int? UsuarioCreacionId,
    DateTime FechaCreacion,
    int? UsuarioModificacionId,
    DateTime? FechaModificacion,
    bool TieneProductosActivos);
