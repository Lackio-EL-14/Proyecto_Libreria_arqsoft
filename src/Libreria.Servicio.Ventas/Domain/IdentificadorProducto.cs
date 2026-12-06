using System.Text.RegularExpressions;

namespace Libreria.Servicio.Ventas.Domain;

/// <summary>Regla única para los identificadores ObjectId que Ventas recibe desde Productos.</summary>
public static partial class IdentificadorProducto
{
    public static string Normalizar(string? valor) =>
        Texto.Normalizar(valor).ToLowerInvariant();

    public static bool EsValido(string? valor) =>
        ObjectIdMongo().IsMatch(Normalizar(valor));

    [GeneratedRegex("^[0-9a-f]{24}$", RegexOptions.CultureInvariant)]
    private static partial Regex ObjectIdMongo();
}
