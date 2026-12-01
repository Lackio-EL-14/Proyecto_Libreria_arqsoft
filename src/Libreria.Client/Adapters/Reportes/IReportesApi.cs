using Libreria.Client.Clients.Common;
using Libreria.Client.DTOs.Common;
using Libreria.Client.DTOs.Reportes;

namespace Libreria.Client.Adapters.Reportes;

/// <summary>
/// Patrón Adapter, interfaz destino: el puente de la UI hacia el MS Reportes (ruta <c>api/reportes</c>
/// del gateway). Cada reporte llega como archivo (PDF) y la página lo entrega al navegador: la pestaña
/// nueva del navegador no tiene el token, así que nunca llama al gateway directamente.
/// Las lecturas lanzan <see cref="ServicioNoDisponibleException"/> si el MS no responde.
/// </summary>
public interface IReportesApi
{
    /// <summary>Reporte 1: <c>GET api/reportes/comprobante/{ventaId}</c>; <c>null</c> si la venta no existe.</summary>
    Task<ArchivoApi?> ObtenerComprobanteAsync(int ventaId, CancellationToken ct = default);

    /// <summary>Reporte 2: <c>GET api/reportes/ventas-por-cliente</c> (lista ordenada, Ventas + Clientes).</summary>
    Task<ArchivoApi?> ObtenerVentasPorClienteAsync(FiltroVentasPorCliente filtro, CancellationToken ct = default);

    /// <summary>Reporte 3: <c>GET api/reportes/ventas-por-categoria</c> (sumariado con gráfico, Ventas + Productos).</summary>
    Task<ArchivoApi?> ObtenerVentasPorCategoriaAsync(RangoFechas rango, CancellationToken ct = default);
}
