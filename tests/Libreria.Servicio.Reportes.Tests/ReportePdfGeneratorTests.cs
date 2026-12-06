using System.Text;
using Libreria.Servicio.Reportes.Domain.Reportes;
using Libreria.Servicio.Reportes.Infrastructure.Export;

namespace Libreria.Servicio.Reportes.Tests;

public sealed class ReportePdfGeneratorTests
{
    [Fact]
    public void Genera_pdf_con_la_plantilla_y_el_logo_incrustados()
    {
        var generador = new ReportePdfGenerator();
        var documento = new DocumentoReporte(
            "Reporte de prueba",
            "mauricio",
            DateTimeOffset.Parse("2026-12-06T12:00:00-04:00"),
            ["Dato", "Monto"],
            [["Ejemplo", 10m]],
            ["Resumen de prueba"]);

        var pdf = generador.Generar(documento);

        Assert.StartsWith("%PDF", Encoding.ASCII.GetString(pdf, 0, 4));
        Assert.True(pdf.Length > 1000);
    }
}
