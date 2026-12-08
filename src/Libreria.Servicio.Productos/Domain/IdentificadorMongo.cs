namespace Libreria.Servicio.Productos.Domain;

/// <summary>
/// Valida el formato del Id puro sin depender de MongoDB.
/// </summary>
public static class IdentificadorMongo
{
    public static bool EsValido(string? valor) =>
        valor is { Length: 24 } &&
        valor.All(c => c is >= '0' and <= '9'
                        or >= 'a' and <= 'f');
}
