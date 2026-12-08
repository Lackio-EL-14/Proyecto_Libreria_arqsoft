using Libreria.Servicio.Ventas.Application.Models.Ventas;
using Libreria.Servicio.Ventas.Domain;

namespace Libreria.Servicio.Ventas.Application.Ports.Primary;

/// <summary>Puerto de entrada para las consultas de Ventas.</summary>
public interface IVentaConsultasFacade
{
    Task<Result<IReadOnlyList<VentaResumen>>> ListarAsync(
        FiltroVentasInput filtro,
        CancellationToken cancellationToken = default);

    Task<Result<VentaDetalle>> ObtenerDetalleAsync(
        int ventaId,
        bool incluirGanancia,
        CancellationToken cancellationToken = default);

    Task<Result<ComprobanteVenta>> ObtenerComprobanteAsync(
        int ventaId,
        CancellationToken cancellationToken = default);
}
