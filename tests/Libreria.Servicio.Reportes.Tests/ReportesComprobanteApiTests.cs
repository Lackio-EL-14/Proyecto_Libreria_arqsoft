using System.Net;
using System.Net.Http.Headers;
using System.Text;
using Libreria.Servicio.Reportes.Domain;
using Libreria.Servicio.Reportes.Domain.Reportes;
using Libreria.Servicio.Reportes.Tests.Api;
using Libreria.Servicio.Reportes.Tests.Seguridad;

namespace Libreria.Servicio.Reportes.Tests;

public sealed class ReportesComprobanteApiTests
{
    [Fact]
    public async Task Vendedor_recibe_pdf_con_iniciales_del_vendedor_y_datos_del_reporte()
    {
        using var fabrica = new ReportesApiFactory();
        using var http = fabrica.CreateClient();
        using var solicitud = Solicitud(TokensDePrueba.Vendedor());

        using var respuesta = await http.SendAsync(solicitud);

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.Equal("application/pdf", respuesta.Content.Headers.ContentType?.MediaType);
        Assert.Equal("comprobante-venta-42.pdf", respuesta.Content.Headers.ContentDisposition?.FileNameStar
            ?? respuesta.Content.Headers.ContentDisposition?.FileName?.Trim('"'));
        var pdf = await respuesta.Content.ReadAsByteArrayAsync();
        Assert.StartsWith("%PDF", Encoding.ASCII.GetString(pdf, 0, 4));
        var documento = fabrica.Pdf.UltimoDocumento!;
        // Datos generales arriba del detalle (con el vendedor solo por sus iniciales); totales abajo.
        Assert.Contains(documento.Encabezado!, linea => linea.StartsWith("Vendedor: MP ·", StringComparison.Ordinal));
        Assert.Contains(documento.Encabezado!, linea => linea.StartsWith("Venta N.º 42 · Fecha:", StringComparison.Ordinal));
        Assert.Contains(documento.Resumen!, linea => linea.StartsWith("TOTAL: Bs ", StringComparison.Ordinal) && linea.EndsWith(",50", StringComparison.Ordinal));
        Assert.Contains(documento.Resumen!, linea => linea.Contains("ciento veinticinco 50/100 bolivianos"));
    }

    [Theory]
    [InlineData("404", HttpStatusCode.NotFound)]
    [InlineData("409", HttpStatusCode.Conflict)]
    [InlineData("503", HttpStatusCode.ServiceUnavailable)]
    public async Task Conserva_los_errores_del_contrato(string tipo, HttpStatusCode esperado)
    {
        var ventas = new VentasReportesApiFalsa
        {
            Resultado = tipo switch
            {
                "404" => Result<ComprobanteReporte>.Fallo(Result.NoEncontrado("La venta no existe.")),
                "409" => Result<ComprobanteReporte>.Fallo(Result.Conflicto("Estado", "La venta no está completada.")),
                _ => Result<ComprobanteReporte>.Fallo(Result.NoDisponible("Ventas no está disponible."))
            }
        };
        using var fabrica = new ReportesApiFactory(ventas);
        using var http = fabrica.CreateClient();
        using var respuesta = await http.SendAsync(Solicitud(TokensDePrueba.Vendedor()));

        Assert.Equal(esperado, respuesta.StatusCode);
    }

    [Fact]
    public async Task Solo_administrador_y_vendedor_pueden_descargar_comprobante()
    {
        using var fabrica = new ReportesApiFactory();
        using var http = fabrica.CreateClient();
        using var solicitud = Solicitud(TokensDePrueba.Admin());

        using var respuesta = await http.SendAsync(solicitud);

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
    }

    private static HttpRequestMessage Solicitud(string token)
    {
        var solicitud = new HttpRequestMessage(HttpMethod.Get, "api/reportes/comprobante/42");
        solicitud.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return solicitud;
    }
}
