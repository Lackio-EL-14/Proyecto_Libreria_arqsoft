using System.Net;
using System.Net.Http.Headers;
using Libreria.Client.Adapters.Reportes;
using Libreria.Client.Clients.Common;
using Libreria.Client.DTOs.Reportes;
using Libreria.Client.Tests.Clients;

namespace Libreria.Client.Tests.Adapters;

/// <summary>US-142: el adaptador pide cada reporte por la ruta del contrato y devuelve el PDF.</summary>
public sealed class ReportesApiAdapterTests
{
    private static readonly byte[] Pdf = "%PDF-1.7 prueba"u8.ToArray();

    [Fact]
    public async Task El_comprobante_llega_como_PDF_con_su_nombre()
    {
        var manejador = new ManejadorPdf(HttpStatusCode.OK, "comprobante-venta-1.pdf");
        var reportes = new ReportesApiAdapter(ManejadorHttpFalso.CrearFabrica(manejador));

        var archivo = await reportes.ObtenerComprobanteAsync(1);

        Assert.Equal("http://localhost:5080/api/reportes/comprobante/1", manejador.UltimaPeticion!.RequestUri!.AbsoluteUri);
        Assert.NotNull(archivo);
        Assert.Equal(Pdf, archivo.Contenido);
        Assert.Equal("application/pdf", archivo.TipoContenido);
        Assert.Equal("comprobante-venta-1.pdf", archivo.NombreArchivo);
    }

    [Fact]
    public async Task Sin_nombre_en_la_respuesta_se_usa_uno_por_defecto()
    {
        var manejador = new ManejadorPdf(HttpStatusCode.OK, nombre: null);
        var reportes = new ReportesApiAdapter(ManejadorHttpFalso.CrearFabrica(manejador));

        var archivo = await reportes.ObtenerComprobanteAsync(7);

        Assert.Equal("comprobante-venta-7.pdf", archivo!.NombreArchivo);
    }

    [Fact]
    public async Task El_comprobante_de_una_venta_inexistente_es_null()
    {
        var reportes = new ReportesApiAdapter(ManejadorHttpFalso.CrearFabrica(new ManejadorHttpFalso(HttpStatusCode.NotFound)));

        Assert.Null(await reportes.ObtenerComprobanteAsync(99));
    }

    [Fact]
    public async Task El_reporte_2_envia_el_rango_y_el_orden()
    {
        var manejador = new ManejadorPdf(HttpStatusCode.OK, "ventas-por-cliente.pdf");
        var reportes = new ReportesApiAdapter(ManejadorHttpFalso.CrearFabrica(manejador));

        await reportes.ObtenerVentasPorClienteAsync(
            new FiltroVentasPorCliente(new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 30), OrdenVentasPorCliente.Nombre, false));

        Assert.Equal(
            "http://localhost:5080/api/reportes/ventas-por-cliente?desde=2026-11-01&hasta=2026-11-30&orden=Nombre&descendente=false",
            manejador.UltimaPeticion!.RequestUri!.AbsoluteUri);
    }

    [Fact]
    public async Task El_reporte_3_envia_el_rango()
    {
        var manejador = new ManejadorPdf(HttpStatusCode.OK, "ventas-por-categoria.pdf");
        var reportes = new ReportesApiAdapter(ManejadorHttpFalso.CrearFabrica(manejador));

        await reportes.ObtenerVentasPorCategoriaAsync(new RangoFechas(new DateOnly(2026, 11, 1), new DateOnly(2026, 12, 7)));

        Assert.Equal(
            "http://localhost:5080/api/reportes/ventas-por-categoria?desde=2026-11-01&hasta=2026-12-07",
            manejador.UltimaPeticion!.RequestUri!.AbsoluteUri);
    }

    [Theory]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    [InlineData(HttpStatusCode.BadGateway)]
    public async Task Con_Reportes_caido_lanza_ServicioNoDisponible(HttpStatusCode estado)
    {
        var reportes = new ReportesApiAdapter(ManejadorHttpFalso.CrearFabrica(new ManejadorHttpFalso(estado)));

        await Assert.ThrowsAsync<ServicioNoDisponibleException>(() => reportes.ObtenerComprobanteAsync(1));
    }

    [Fact]
    public async Task Sin_conexion_lanza_ServicioNoDisponible()
    {
        var reportes = new ReportesApiAdapter(ManejadorHttpFalso.CrearFabrica(new ManejadorSinConexion()));

        await Assert.ThrowsAsync<ServicioNoDisponibleException>(() => reportes.ObtenerComprobanteAsync(1));
    }

    /// <summary>Responde un PDF con su Content-Disposition, como lo hará el MS Reportes.</summary>
    private sealed class ManejadorPdf(HttpStatusCode estado, string? nombre) : HttpMessageHandler
    {
        public HttpRequestMessage? UltimaPeticion { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            UltimaPeticion = request;
            var contenido = new ByteArrayContent(Pdf);
            contenido.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
            if (nombre is not null)
            {
                contenido.Headers.ContentDisposition = new ContentDispositionHeaderValue("attachment") { FileName = nombre };
            }

            return Task.FromResult(new HttpResponseMessage(estado) { Content = contenido });
        }
    }
}
