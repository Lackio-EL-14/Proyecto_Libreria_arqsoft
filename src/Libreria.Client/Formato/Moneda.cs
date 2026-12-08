using System.Globalization;

namespace Libreria.Client.Formato;

/// <summary>
/// Montos en bolivianos con el mismo formato en todas las pantallas, sin depender del idioma de la
/// computadora donde corre el Front: coma decimal y dos decimales («Bs. 1.234,50»), igual que el
/// carrito de Registrar venta y los PDF de Reportes.
/// </summary>
public static class Moneda
{
    private static readonly CultureInfo CulturaBolivia = CultureInfo.GetCultureInfo("es-BO");

    /// <summary>«1.234,50».</summary>
    public static string Numero(decimal valor) => valor.ToString("N2", CulturaBolivia);

    /// <summary>«Bs. 1.234,50».</summary>
    public static string Bs(decimal valor) => $"Bs. {Numero(valor)}";
}
