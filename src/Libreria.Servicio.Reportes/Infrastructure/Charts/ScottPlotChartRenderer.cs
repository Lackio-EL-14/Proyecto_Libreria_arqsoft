using Libreria.Servicio.Reportes.Application.Abstractions;

namespace Libreria.Servicio.Reportes.Infrastructure.Charts;

/// <summary>Genera gráficos PNG para incrustar en los reportes PDF.</summary>
public sealed class ScottPlotChartRenderer : IReportChartRenderer
{
    public byte[] Render(IReadOnlyList<string> labels, IReadOnlyList<decimal> values)
    {
        using var grafico = new ScottPlot.Plot();
        if (values.Count > 0)
        {
            grafico.Add.Bars(values.Select(v => (double)v).ToArray());
            grafico.Axes.Bottom.SetTicks(
                Enumerable.Range(0, labels.Count).Select(i => (double)i).ToArray(),
                labels.Select(EtiquetaCorta).ToArray());
        }
        grafico.Title("Totales del reporte");
        grafico.YLabel("Importe (Bs)");
        return grafico.GetImage(720, 360).GetImageBytes();
    }

    private static string EtiquetaCorta(string texto) => texto.Length > 18 ? texto[..18] + "…" : texto;
}
