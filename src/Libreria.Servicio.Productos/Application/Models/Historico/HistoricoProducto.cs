namespace Libreria.Servicio.Productos.Application.Models.Historico;

public sealed record HistoricoProducto(
    string Id,
    string Nombre,
    bool Activo,
    IReadOnlyList<HistoricoCostoItem> Historial);