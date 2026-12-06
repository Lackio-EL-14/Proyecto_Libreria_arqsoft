using Libreria.Servicio.Reportes.Domain;
using Libreria.Servicio.Reportes.Domain.Reportes;

namespace Libreria.Servicio.Reportes.Application.Abstractions;

public interface IVentasReportesApi
{
    Task<Result<ComprobanteReporte>> ObtenerComprobanteAsync(int ventaId, CancellationToken cancellationToken);
    Task<Result<VentaDetalleReporte>> ObtenerDetalleAsync(int ventaId, CancellationToken cancellationToken);
    Task<Result<IReadOnlyList<VentaReporte>>> ListarAsync(DateOnly? desde, DateOnly? hasta, CancellationToken cancellationToken);
}

public interface IClientesReportesApi
{
    Task<Result<IReadOnlyList<ClienteReporte>>> ListarAsync(CancellationToken cancellationToken);
}

public interface IProductosReportesApi
{
    Task<Result<IReadOnlyList<ProductoReporte>>> ListarAsync(CancellationToken cancellationToken);
}

public interface IReportChartRenderer
{
    byte[] Render(IReadOnlyList<string> labels, IReadOnlyList<decimal> values);
}

public interface IReportePdfGenerator
{
    byte[] Generar(DocumentoReporte documento, byte[]? grafico = null);
}
