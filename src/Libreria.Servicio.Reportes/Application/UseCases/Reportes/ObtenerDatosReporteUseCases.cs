using Libreria.Servicio.Reportes.Application.Abstractions;
using Libreria.Servicio.Reportes.Domain;
using Libreria.Servicio.Reportes.Domain.Reportes;

namespace Libreria.Servicio.Reportes.Application.UseCases.Reportes;

public sealed class ObtenerComprobanteReporteUseCase(IVentasReportesApi ventas)
{
    public Task<Result<ComprobanteReporte>> EjecutarAsync(int ventaId, CancellationToken ct) =>
        ventaId > 0
            ? ValidarEstadoAsync(ventaId, ct)
            : Task.FromResult(Result<ComprobanteReporte>.Error("El Id de la venta debe ser mayor a cero."));

    private async Task<Result<ComprobanteReporte>> ValidarEstadoAsync(int ventaId, CancellationToken ct)
    {
        var resultado = await ventas.ObtenerComprobanteAsync(ventaId, ct);
        if (resultado.IsError) return resultado;
        return resultado.Valor.Estado is "Completada" or "Anulada"
            ? resultado
            : Result<ComprobanteReporte>.Fallo(Result.Conflicto(
                nameof(ComprobanteReporte.Estado),
                "El comprobante solo está disponible para ventas completadas o anuladas."));
    }
}

public sealed class ObtenerVentasPorClienteUseCase(IVentasReportesApi ventas, IClientesReportesApi clientes)
{
    public async Task<Result<IReadOnlyList<VentasPorClienteReporte>>> EjecutarAsync(
        DateOnly desde, DateOnly hasta, string orden, bool descendente, CancellationToken ct)
    {
        if (hasta < desde)
            return Result<IReadOnlyList<VentasPorClienteReporte>>.Error("La fecha hasta no puede ser anterior a desde.");
        if (orden is not ("Monto" or "Nombre"))
            return Result<IReadOnlyList<VentasPorClienteReporte>>.Error("El orden debe ser Monto o Nombre.");

        var ventasResult = await ventas.ListarAsync(desde, hasta, ct);
        if (ventasResult.IsError) return Result<IReadOnlyList<VentasPorClienteReporte>>.Fallo(ventasResult);
        var clientesResult = await clientes.ListarAsync(ct);
        if (clientesResult.IsError) return Result<IReadOnlyList<VentasPorClienteReporte>>.Fallo(clientesResult);

        var nombres = clientesResult.Valor.ToDictionary(c => c.Id, c => c.RazonSocial);
        var filas = ventasResult.Valor.Where(v => EstadosQueCuentan.Cuenta(v.Estado))
            .GroupBy(v => v.ClienteId)
            .Select(grupo => new VentasPorClienteReporte(
                grupo.Key,
                nombres.GetValueOrDefault(grupo.Key) ?? grupo.First().ClienteRazonSocial,
                grupo.Sum(v => v.Total)))
            .ToArray();
        var ordenadas = orden == "Monto"
            ? descendente ? filas.OrderByDescending(f => f.Monto).ThenBy(f => f.Cliente) : filas.OrderBy(f => f.Monto).ThenBy(f => f.Cliente)
            : descendente ? filas.OrderByDescending(f => f.Cliente) : filas.OrderBy(f => f.Cliente);
        return Result<IReadOnlyList<VentasPorClienteReporte>>.Success(ordenadas.ToArray());
    }
}

public sealed class ObtenerVentasPorCategoriaUseCase(IVentasReportesApi ventas, IProductosReportesApi productos)
{
    private const string SinCategoria = "Sin categoría";

    public async Task<Result<IReadOnlyList<VentasPorCategoriaReporte>>> EjecutarAsync(
        DateOnly desde, DateOnly hasta, CancellationToken ct)
    {
        if (hasta < desde)
            return Result<IReadOnlyList<VentasPorCategoriaReporte>>.Error("La fecha hasta no puede ser anterior a desde.");

        var ventasResult = await ventas.ListarAsync(desde, hasta, ct);
        if (ventasResult.IsError) return Result<IReadOnlyList<VentasPorCategoriaReporte>>.Fallo(ventasResult);
        var productosResult = await productos.ListarAsync(ct);
        if (productosResult.IsError) return Result<IReadOnlyList<VentasPorCategoriaReporte>>.Fallo(productosResult);

        var productosPorId = productosResult.Valor.ToDictionary(p => p.Id, p => p.Categoria ?? SinCategoria);
        var totales = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);
        foreach (var venta in ventasResult.Valor.Where(v => EstadosQueCuentan.Cuenta(v.Estado)))
        {
            var detalle = await ventas.ObtenerDetalleAsync(venta.Id, ct);
            if (detalle.IsError) return Result<IReadOnlyList<VentasPorCategoriaReporte>>.Fallo(detalle);
            foreach (var linea in detalle.Valor.Lineas)
            {
                // Si el producto ya no aparece en Productos, su importe no se pierde: así el total
                // coincide con el del reporte de ventas por cliente.
                var categoria = productosPorId.GetValueOrDefault(linea.ProductoId) ?? SinCategoria;
                totales[categoria] = totales.GetValueOrDefault(categoria) + linea.Importe;
            }
        }

        return Result<IReadOnlyList<VentasPorCategoriaReporte>>.Success(totales
            .Select(kv => new VentasPorCategoriaReporte(kv.Key, kv.Value))
            .OrderByDescending(f => f.Monto).ToArray());
    }
}

/// <summary>
/// Ventas que cuentan en los reportes: las confirmadas por la saga. «Pendiente» todavía no tiene el stock
/// descontado (puede terminar rechazada) y «Anulada» y «Rechazada» no son ventas; «Anulando» sigue siendo
/// una venta válida hasta que Productos confirma la restauración.
/// </summary>
internal static class EstadosQueCuentan
{
    private static readonly HashSet<string> Estados = new(StringComparer.OrdinalIgnoreCase) { "Completada", "Anulando" };

    public static bool Cuenta(string? estado) => estado is not null && Estados.Contains(estado);
}
