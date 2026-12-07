using Libreria.Servicio.Reportes.Domain.Reportes;

namespace Libreria.Servicio.Reportes.Tests;

public sealed class HoraBoliviaTests
{
    [Fact]
    public void Una_fecha_utc_se_muestra_en_hora_de_Bolivia()
    {
        var utc = new DateTime(2026, 12, 8, 1, 30, 0, DateTimeKind.Utc);

        Assert.Equal(new DateTime(2026, 12, 7, 21, 30, 0), HoraBolivia.DesdeUtc(utc));
    }

    [Fact]
    public void Una_fecha_sin_zona_se_asume_utc()
    {
        var sinZona = new DateTime(2026, 12, 8, 14, 0, 0, DateTimeKind.Unspecified);

        Assert.Equal(new DateTime(2026, 12, 8, 10, 0, 0), HoraBolivia.DesdeUtc(sinZona));
    }
}
