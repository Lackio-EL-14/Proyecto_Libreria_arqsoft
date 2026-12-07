using System.Globalization;
using Libreria.Servicio.Reportes.Application.Abstractions;
using Libreria.Servicio.Reportes.Domain.Reportes;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace Libreria.Servicio.Reportes.Infrastructure.Export;

/// <summary>Plantilla PDF compartida para los reportes del proyecto.</summary>
public sealed class ReportePdfGenerator : IReportePdfGenerator
{
    private const string Azul = "#1E3A5F";
    private const string Verde = "#3B694F";
    private const string Fondo = "#F9F8F5";
    private const string Borde = "#E2DFD8";
    private static readonly CultureInfo Cultura = CultureInfo.GetCultureInfo("es-BO");

    public byte[] Generar(DocumentoReporte documento, byte[]? grafico = null)
    {
        QuestPDF.Settings.License = LicenseType.Community;
        var logo = ObtenerLogo();
        return Document.Create(contenedor => contenedor.Page(pagina =>
        {
            pagina.Size(PageSizes.A4);
            pagina.Margin(30);
            pagina.DefaultTextStyle(estilo => estilo.FontSize(10));
            pagina.Header().BorderBottom(2).BorderColor(Verde).PaddingBottom(8).Row(fila =>
            {
                fila.ConstantItem(52).Image(logo);
                fila.RelativeItem().PaddingLeft(12).AlignMiddle().Column(columna =>
                {
                    columna.Item().Text("LIBRERÍA").FontSize(10).FontColor(Verde).SemiBold();
                    columna.Item().Text(documento.Titulo).FontSize(18).FontColor(Azul).SemiBold();
                });
            });
            pagina.Content().PaddingVertical(15).Column(columna =>
            {
                columna.Spacing(10);
                if (documento.Encabezado is { Count: > 0 } encabezado)
                {
                    // Datos generales (comprobante): antes del detalle, como en un recibo.
                    columna.Item().Border(0.5f).BorderColor(Borde).Padding(8).Column(datos =>
                    {
                        datos.Spacing(3);
                        foreach (var linea in encabezado)
                            datos.Item().Text(linea).FontColor(Azul);
                    });
                }
                columna.Item().Table(tabla =>
                {
                    tabla.ColumnsDefinition(definicion =>
                    {
                        foreach (var _ in documento.Columnas) definicion.RelativeColumn();
                    });
                    tabla.Header(cabecera =>
                    {
                        foreach (var titulo in documento.Columnas)
                            cabecera.Cell().Background(Azul).Padding(6).Text(titulo).FontColor(Colors.White).SemiBold();
                    });
                    foreach (var fila in documento.Filas)
                    foreach (var valor in fila)
                        tabla.Cell().BorderBottom(0.5f).BorderColor(Borde).Padding(6)
                            .Text(Formatear(valor));
                });
                if (grafico is { Length: > 0 }) columna.Item().Image(grafico);
                foreach (var linea in documento.Resumen ?? [])
                    columna.Item().Background(Fondo).Padding(8).Text(linea).FontColor(Verde).SemiBold();
            });
            pagina.Footer().AlignRight().DefaultTextStyle(estilo => estilo.FontSize(8).FontColor(Azul)).Text(texto =>
            {
                texto.Span($"Reporte generado: {documento.Usuario} – {documento.GeneradoEn.ToOffset(HoraBolivia.Desfase):dd/MM/yyyy HH:mm} (UTC-04:00)  ·  Página ");
                texto.CurrentPageNumber();
                texto.Span(" de ");
                texto.TotalPages();
            });
        })).GeneratePdf();
    }

    private static string Formatear(object? valor) => valor switch
    {
        decimal numero => numero.ToString("N2", Cultura),
        DateTime fecha => fecha.ToString("dd/MM/yyyy HH:mm", Cultura),
        _ => Convert.ToString(valor, Cultura) ?? string.Empty
    };

    private static byte[] ObtenerLogo()
    {
        using var stream = typeof(ReportePdfGenerator).Assembly.GetManifestResourceStream("ReportLogo.svg")
            ?? throw new InvalidOperationException("No se encontró el logo del proyecto.");
        using var reader = new StreamReader(stream);
        var svg = reader.ReadToEnd();
        return Document.Create(c => c.Page(p =>
        {
            p.Size(120, 120);
            p.Margin(0);
            p.Content().Svg(svg);
        })).GenerateImages(new ImageGenerationSettings { RasterDpi = 144 }).Single();
    }
}
