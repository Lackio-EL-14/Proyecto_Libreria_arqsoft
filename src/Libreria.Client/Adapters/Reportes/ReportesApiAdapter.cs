using System.Globalization;
using Libreria.Client.Adapters.DependencyInjection;
using Libreria.Client.Clients.Common;
using Libreria.Client.DTOs.Common;
using Libreria.Client.DTOs.Reportes;
using static Libreria.Client.Clients.Common.ConsultaHttp;

namespace Libreria.Client.Adapters.Reportes;

/// <summary>
/// Patrón Adapter: adapta el <c>HttpClient</c> «ApiGateway» a la interfaz destino <see cref="IReportesApi"/>.
/// Arma la URL, envía el token y devuelve el PDF con su nombre y tipo de contenido.
/// </summary>
public sealed class ReportesApiAdapter : ApiClientBase, IReportesApi
{
    private const string Ruta = "api/reportes";

    public ReportesApiAdapter(IHttpClientFactory fabrica)
        : base(fabrica.CreateClient(ApiGateway.NombreCliente), "Reportes")
    {
    }

    public Task<ArchivoApi?> ObtenerComprobanteAsync(int ventaId, CancellationToken ct = default) =>
        LeerArchivoAsync($"{Ruta}/comprobante/{ventaId}", $"comprobante-venta-{ventaId}.pdf", ct);

    public Task<ArchivoApi?> ObtenerVentasPorClienteAsync(FiltroVentasPorCliente filtro, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(filtro);
        var consulta = Armar(
            ("desde", Fecha(filtro.Desde)),
            ("hasta", Fecha(filtro.Hasta)),
            ("orden", filtro.Orden.ToString()),
            ("descendente", Booleano(filtro.Descendente)));
        return LeerArchivoAsync($"{Ruta}/ventas-por-cliente{consulta}", "ventas-por-cliente.pdf", ct);
    }

    public Task<ArchivoApi?> ObtenerVentasPorCategoriaAsync(RangoFechas rango, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(rango);
        var consulta = Armar(("desde", Fecha(rango.Desde)), ("hasta", Fecha(rango.Hasta)));
        return LeerArchivoAsync($"{Ruta}/ventas-por-categoria{consulta}", "ventas-por-categoria.pdf", ct);
    }

    private static string Fecha(DateOnly fecha) => fecha.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
}
