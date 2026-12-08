using Libreria.Servicio.Reportes.Application.Abstractions;

namespace Libreria.Servicio.Reportes.Infrastructure.Charts;

/// <summary>Genera gráficos PNG para incrustar en los reportes PDF.</summary>
public sealed class ScottPlotChartRenderer : IReportChartRenderer
{
    private static readonly ScottPlot.Color Azul = ScottPlot.Color.FromHex("#1E3A5F");
    private static readonly ScottPlot.Color Verde = ScottPlot.Color.FromHex("#3B694F");

    public byte[] Render(IReadOnlyList<string> labels, IReadOnlyList<decimal> values)
    {
        using var grafico = new ScottPlot.Plot();
        if (values.Count > 0)
        {
            // Línea gráfica del proyecto: los mismos colores que el encabezado y la tabla del PDF.
            var barras = grafico.Add.Bars(values.Select(v => (double)v).ToArray());
            foreach (var barra in barras.Bars)
            {
                barra.FillColor = Verde;
                barra.LineColor = Azul;
            }
            grafico.Axes.Bottom.SetTicks(
                Enumerable.Range(0, labels.Count).Select(i => (double)i).ToArray(),
                labels.Select(EtiquetaCorta).ToArray());
        }
        // La unidad va en el título: el texto vertical del eje se veía cortado («Import e»).
        grafico.Title("Total vendido por categoría (Bs)");
        return grafico.GetImage(720, 360).GetImageBytes();
    }

    private static string EtiquetaCorta(string texto) => texto.Length > 18 ? texto[..18] + "…" : texto;
}
