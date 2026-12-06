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
    public async Task<Result<IReadOnlyList<VentaReporte>>> EjecutarAsync(
        DateOnly desde, DateOnly hasta, CancellationToken ct)
    {
        if (hasta < desde)
            return Result<IReadOnlyList<VentaReporte>>.Error("La fecha hasta no puede ser anterior a desde.");

        var ventasResult = await ventas.ListarAsync(desde, hasta, ct);
        if (ventasResult.IsError) return Result<IReadOnlyList<VentaReporte>>.Fallo(ventasResult);
        var clientesResult = await clientes.ListarAsync(ct);
        if (clientesResult.IsError) return Result<IReadOnlyList<VentaReporte>>.Fallo(clientesResult);

        return Result<IReadOnlyList<VentaReporte>>.Success(
            ventasResult.Valor.Where(v => !EsVentaExcluida(v.Estado)).ToArray());
    }

    private static bool EsVentaExcluida(string estado) =>
        estado.Equals("Anulada", StringComparison.OrdinalIgnoreCase)
        || estado.Equals("Rechazada", StringComparison.OrdinalIgnoreCase);
}

public sealed class ObtenerVentasPorCategoriaUseCase(IVentasReportesApi ventas, IProductosReportesApi productos)
{
    public async Task<Result<IReadOnlyList<VentaReporte>>> EjecutarAsync(
        DateOnly desde, DateOnly hasta, CancellationToken ct)
    {
        if (hasta < desde)
            return Result<IReadOnlyList<VentaReporte>>.Error("La fecha hasta no puede ser anterior a desde.");

        var ventasResult = await ventas.ListarAsync(desde, hasta, ct);
        if (ventasResult.IsError) return Result<IReadOnlyList<VentaReporte>>.Fallo(ventasResult);
        var productosResult = await productos.ListarAsync(ct);
        if (productosResult.IsError) return Result<IReadOnlyList<VentaReporte>>.Fallo(productosResult);
        return Result<IReadOnlyList<VentaReporte>>.Success(ventasResult.Valor);
    }
}
