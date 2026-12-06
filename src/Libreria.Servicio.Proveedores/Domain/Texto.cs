using System.Text.RegularExpressions;

namespace Libreria.Servicio.Proveedores.Domain;

public static partial class Texto
{
    public static string Normalizar(string? valor) =>
        string.IsNullOrWhiteSpace(valor) ? string.Empty : EspaciosEnBlanco().Replace(valor.Trim(), " ");

    public static string? NormalizarOpcional(string? valor)
    {
        var normalizado = Normalizar(valor);
        return normalizado.Length == 0 ? null : normalizado;
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex EspaciosEnBlanco();
}
