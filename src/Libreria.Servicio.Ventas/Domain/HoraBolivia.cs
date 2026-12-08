namespace Libreria.Servicio.Ventas.Domain;

/// <summary>
/// Las fechas se guardan en UTC; los días que elige el usuario (filtros «desde» y «hasta») son días de
/// Bolivia, que usa UTC−4 todo el año (sin horario de verano), igual que el Front (<c>FechaLocal</c>).
/// </summary>
public static class HoraBolivia
{
    public static readonly TimeSpan Desfase = TimeSpan.FromHours(-4);

    /// <summary>Instante UTC en que empieza el día <paramref name="dia"/> en Bolivia (00:00 → 04:00 UTC).</summary>
    public static DateTime InicioDelDiaUtc(DateOnly dia) =>
        DateTime.SpecifyKind(dia.ToDateTime(TimeOnly.MinValue) - Desfase, DateTimeKind.Utc);
}
