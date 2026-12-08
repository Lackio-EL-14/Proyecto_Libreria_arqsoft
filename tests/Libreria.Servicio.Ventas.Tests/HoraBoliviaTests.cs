using Libreria.Servicio.Ventas.Domain;

namespace Libreria.Servicio.Ventas.Tests;

public sealed class HoraBoliviaTests
{
    [Fact]
    public void El_dia_de_Bolivia_empieza_a_las_cuatro_de_la_mañana_utc()
    {
        var inicio = HoraBolivia.InicioDelDiaUtc(new DateOnly(2026, 12, 7));

        Assert.Equal(new DateTime(2026, 12, 7, 4, 0, 0), inicio);
        Assert.Equal(DateTimeKind.Utc, inicio.Kind);
    }

    [Fact]
    public void Una_venta_de_las_21_30_en_Bolivia_cae_dentro_del_mismo_dia()
    {
        var ventaUtc = new DateTime(2026, 12, 8, 1, 30, 0, DateTimeKind.Utc); // 07/12 21:30 en Bolivia
        var dia = new DateOnly(2026, 12, 7);

        Assert.True(ventaUtc >= HoraBolivia.InicioDelDiaUtc(dia));
        Assert.True(ventaUtc < HoraBolivia.InicioDelDiaUtc(dia.AddDays(1)));
    }
}
