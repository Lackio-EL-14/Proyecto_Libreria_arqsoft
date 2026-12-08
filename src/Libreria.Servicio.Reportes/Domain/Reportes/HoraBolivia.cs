namespace Libreria.Servicio.Reportes.Domain.Reportes;

/// <summary>
/// Ventas entrega las fechas en UTC; los reportes las muestran en hora de Bolivia (UTC−4 todo el año, sin
/// horario de verano), igual que el Front (<c>FechaLocal</c>) y que el pie «Reporte generado».
/// </summary>
public static class HoraBolivia
{
    public static readonly TimeSpan Desfase = TimeSpan.FromHours(-4);

    /// <summary>Convierte una fecha UTC (o sin zona, que se asume UTC) a la hora de Bolivia.</summary>
    public static DateTime DesdeUtc(DateTime fecha)
    {
        var utc = fecha.Kind == DateTimeKind.Local
            ? fecha.ToUniversalTime()
            : DateTime.SpecifyKind(fecha, DateTimeKind.Utc);
        return DateTime.SpecifyKind(utc + Desfase, DateTimeKind.Unspecified);
    }
}
