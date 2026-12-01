using Libreria.Client.Clients.Common;
using Libreria.Client.DTOs.Common;
using Libreria.Client.DTOs.Ventas;

namespace Libreria.Client.Adapters.Ventas;

/// <summary>
/// Patrón Adapter, interfaz destino: el puente de la UI hacia el MS Ventas (ruta <c>api/ventas</c> del
/// gateway). Las páginas dependen solo de esta interfaz. Las lecturas lanzan
/// <see cref="ServicioNoDisponibleException"/> si el MS no responde; las escrituras devuelven
/// <see cref="ResultadoApi"/> y nunca lanzan.
/// </summary>
/// <remarks>
/// El registro y la anulación responden 202: la saga sigue en segundo plano y la página consulta
/// <see cref="ObtenerEstadoAsync"/> hasta que la venta llega a un estado final (<see cref="EstadosVenta.EsFinal"/>).
/// </remarks>
public interface IVentasApi
{
    /// <summary><c>POST api/ventas</c> → 202 con el Id de la venta «Pendiente». Idempotente por <c>SolicitudId</c>.</summary>
    Task<(ResultadoApi Resultado, VentaRegistradaDto? Venta)> RegistrarVentaAsync(
        RegistrarVentaInput input, CancellationToken ct = default);

    /// <summary><c>GET api/ventas/{id}/estado</c>; <c>null</c> si la venta no existe.</summary>
    Task<EstadoVentaDto?> ObtenerEstadoAsync(int id, CancellationToken ct = default);

    /// <summary><c>GET api/ventas</c>: una fila por venta, con filtros y orden.</summary>
    Task<IReadOnlyList<VentaResumenDto>> ObtenerVentasAsync(FiltroVentas filtro, CancellationToken ct = default);

    /// <summary><c>GET api/ventas/{id}</c>: todos los datos para el modal; <c>null</c> si no existe.</summary>
    Task<VentaDetalleDto?> ObtenerVentaAsync(int id, CancellationToken ct = default);

    /// <summary><c>POST api/ventas/{id}/anular</c> → 202: la venta pasa a «Anulando» y la saga restaura el stock.</summary>
    Task<ResultadoApi> AnularVentaAsync(int id, AnularVentaInput input, CancellationToken ct = default);
}
