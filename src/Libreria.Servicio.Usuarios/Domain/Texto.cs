using System.Text.RegularExpressions;

namespace Libreria.Servicio.Usuarios.Domain;

/// <summary>
/// Normalización de textos del dominio (bug del docente, US-167): todo campo de texto se limpia
/// al crear y al editar, <b>antes</b> de validar longitud, formato y obligatoriedad.
/// </summary>
public static partial class Texto
{
    /// <summary>
    /// Quita los espacios del inicio y del final y reduce cualquier secuencia de espacios en blanco
    /// (espacios, tabuladores, saltos de línea, NBSP) a un solo espacio. <c>null</c> o solo
    /// espacios devuelve una cadena vacía.
    /// </summary>
    public static string Normalizar(string? valor) =>
        string.IsNullOrWhiteSpace(valor) ? string.Empty : EspaciosEnBlanco().Replace(valor.Trim(), " ");

    /// <summary>Como <see cref="Normalizar"/>, pero devuelve <c>null</c> si el texto queda vacío (campos opcionales).</summary>
    public static string? NormalizarOpcional(string? valor)
    {
        var normalizado = Normalizar(valor);
        return normalizado.Length == 0 ? null : normalizado;
    }

    // \s de .NET incluye el NBSP (U+00A0) y los demás separadores Unicode.
    [GeneratedRegex(@"\s+")]
    private static partial Regex EspaciosEnBlanco();
}
