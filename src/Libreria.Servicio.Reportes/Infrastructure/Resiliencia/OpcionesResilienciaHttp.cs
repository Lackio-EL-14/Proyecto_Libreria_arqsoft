namespace Libreria.Servicio.Reportes.Infrastructure.Resiliencia;

public sealed class OpcionesResilienciaHttp
{
    public const string Seccion = "ResilienciaHttp";

    public int TimeoutPorIntentoSegundos { get; set; } = 5;
    public int TimeoutTotalSegundos { get; set; } = 15;
    public int MaxReintentos { get; set; } = 2;
    public int EsperaBaseReintentoMs { get; set; } = 400;
    public double ProporcionFallas { get; set; } = 0.5;
    public int MinimoPeticiones { get; set; } = 3;
    public int VentanaMuestreoSegundos { get; set; } = 30;
    public int DuracionCircuitoAbiertoSegundos { get; set; } = 15;

    public TimeSpan TimeoutPorIntento => TimeSpan.FromSeconds(TimeoutPorIntentoSegundos);
    public TimeSpan TimeoutTotal => TimeSpan.FromSeconds(TimeoutTotalSegundos);
    public TimeSpan EsperaBaseReintento => TimeSpan.FromMilliseconds(EsperaBaseReintentoMs);
    public TimeSpan VentanaMuestreo => TimeSpan.FromSeconds(VentanaMuestreoSegundos);
    public TimeSpan DuracionCircuitoAbierto => TimeSpan.FromSeconds(DuracionCircuitoAbiertoSegundos);

    public static OpcionesResilienciaHttp Desde(IConfiguration? configuration)
    {
        var options = new OpcionesResilienciaHttp();
        if (configuration is not null)
        {
            configuration.GetSection(Seccion).Bind(options);
        }

        return options;
    }
}
