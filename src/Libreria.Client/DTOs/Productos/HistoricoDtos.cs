namespace Libreria.Client.DTOs.Productos;

public record HistoricoCostoDto(
    DateTime FechaVigencia,
    decimal CostoNuevo,
    decimal? CostoAnterior,
    decimal? VariacionAbsoluta,
    DateTime? FechaVencimiento,
    string? Motivo,
    string? RegistradoPor);

public record HistoricoProductoDto(
    string Id,
    string Nombre,
    bool Activo,
    IReadOnlyList<HistoricoCostoDto> Historial);
