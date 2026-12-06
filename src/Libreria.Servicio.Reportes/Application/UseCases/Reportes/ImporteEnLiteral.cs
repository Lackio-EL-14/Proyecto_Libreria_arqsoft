namespace Libreria.Servicio.Reportes.Application.UseCases.Reportes;

internal static class ImporteEnLiteral
{
    private static readonly string[] Unidades = ["cero", "un", "dos", "tres", "cuatro", "cinco", "seis", "siete", "ocho", "nueve", "diez", "once", "doce", "trece", "catorce", "quince", "dieciséis", "diecisiete", "dieciocho", "diecinueve", "veinte"];
    private static readonly string[] Decenas = ["", "", "veinti", "treinta", "cuarenta", "cincuenta", "sesenta", "setenta", "ochenta", "noventa"];
    private static readonly string[] Centenas = ["", "ciento", "doscientos", "trescientos", "cuatrocientos", "quinientos", "seiscientos", "setecientos", "ochocientos", "novecientos"];

    public static string Convertir(decimal importe)
    {
        var valor = decimal.Round(Math.Abs(importe), 2, MidpointRounding.AwayFromZero);
        var entero = (long)decimal.Truncate(valor);
        var centavos = (int)((valor - entero) * 100);
        var texto = entero switch
        {
            0 => "cero",
            >= 1_000_000 => $"{Grupo((int)(entero / 1_000_000))} {(entero / 1_000_000 == 1 ? "millón" : "millones")} {RestoMiles(entero)}".Trim(),
            >= 1_000 => $"{Grupo((int)(entero / 1000))} mil {Grupo((int)(entero % 1000))}".Trim(),
            _ => Grupo((int)entero)
        };
        return $"{(importe < 0 ? "menos " : "")}{texto} {centavos:00}/100 bolivianos";
    }

    private static string RestoMiles(long valor)
    {
        var resto = valor % 1_000_000;
        return resto == 0 ? "" : resto >= 1000
            ? $"{Grupo((int)(resto / 1000))} mil {Grupo((int)(resto % 1000))}"
            : Grupo((int)resto);
    }

    private static string Grupo(int valor)
    {
        if (valor == 0) return "";
        if (valor == 100) return "cien";
        if (valor <= 20) return Unidades[valor];
        if (valor < 30) return $"veinti{Unidades[valor - 20]}";
        if (valor < 100) return valor % 10 == 0 ? Decenas[valor / 10] : $"{Decenas[valor / 10]} y {Unidades[valor % 10]}";
        var resto = valor % 100;
        return resto == 0 ? Centenas[valor / 100] : $"{Centenas[valor / 100]} {Grupo(resto)}";
    }
}
