using Libreria.Servicio.Ventas.Domain;

namespace Libreria.Servicio.Ventas.Application.Ports.Secondary;

/// <summary>Puerto secundario hacia el MS Productos. Los precios y costos siempre salen de Productos.</summary>
public interface IProductosPort
{
    Task<Result<IReadOnlyList<ProductoParaVenta>>> ObtenerParaVentaAsync(
        IReadOnlyCollection<string> productoIds,
        CancellationToken cancellationToken = default);
}

public sealed record ProductoParaVenta(
    string Id,
    string Nombre,
    decimal PrecioVenta,
    decimal CostoAdquisicion,
    int Stock,
    bool Estado);
