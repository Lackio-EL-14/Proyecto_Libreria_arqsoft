using System.Globalization;
using Libreria.Client.Adapters.DependencyInjection;
using Libreria.Client.Clients.Common;
using Libreria.Client.DTOs.Common;
using Libreria.Client.DTOs.Ventas;
using static Libreria.Client.Clients.Common.ConsultaHttp;

namespace Libreria.Client.Adapters.Ventas;

/// <summary>
/// Patrón Adapter: adapta el <c>HttpClient</c> «ApiGateway» a la interfaz destino <see cref="IVentasApi"/>.
/// Arma la URL, envía el token (handler de US-125) y traduce JSON, <c>ProblemDetails</c> y códigos HTTP
/// a DTOs del Front y a mensajes para la UI.
/// </summary>
public sealed class VentasApiAdapter : ApiClientBase, IVentasApi
{
    private const string Ruta = "api/ventas";

    public VentasApiAdapter(IHttpClientFactory fabrica)
        : base(fabrica.CreateClient(ApiGateway.NombreCliente), "Ventas")
    {
    }

    public Task<(ResultadoApi Resultado, VentaRegistradaDto? Venta)> RegistrarVentaAsync(
        RegistrarVentaInput input, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        return EnviarPostConRespuestaAsync<RegistrarVentaInput, VentaRegistradaDto>(Ruta, input, ct);
    }

    public Task<EstadoVentaDto?> ObtenerEstadoAsync(int id, CancellationToken ct = default) =>
        LeerOpcionalAsync<EstadoVentaDto>($"{Ruta}/{id}/estado", ct);

    public async Task<IReadOnlyList<VentaResumenDto>> ObtenerVentasAsync(FiltroVentas filtro, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(filtro);
        return await LeerAsync<List<VentaResumenDto>>(Ruta + ArmarConsulta(filtro), ct) ?? [];
    }

    public Task<VentaDetalleDto?> ObtenerVentaAsync(int id, CancellationToken ct = default) =>
        LeerOpcionalAsync<VentaDetalleDto>($"{Ruta}/{id}", ct);

    public Task<ResultadoApi> AnularVentaAsync(int id, AnularVentaInput input, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        return EnviarPostAsync($"{Ruta}/{id}/anular", input, ct);
    }

    // Por defecto (fecha descendente) no se envía nada: es el orden del MS.
    private static string ArmarConsulta(FiltroVentas filtro) =>
        Armar(
            ("desde", Fecha(filtro.Desde)),
            ("hasta", Fecha(filtro.Hasta)),
            ("estado", filtro.Estado),
            ("orden", filtro.Orden == OrdenVentas.Fecha ? null : filtro.Orden.ToString()),
            ("descendente", filtro.Descendente ? null : Booleano(false)));

    private static string? Fecha(DateOnly? fecha) =>
        fecha?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
}
