using Libreria.Servicio.Productos.Domain;

namespace Libreria.Servicio.Productos.Application.Models.Stock;

/// <summary>
/// Resultado de una operación de stock.
/// Conserva los productos con problema para responder
/// posteriormente mediante los eventos de la saga.
/// </summary>
public sealed class ResultadoStock : Result
{
    public IReadOnlyList<string> ProductosConProblema { get; }

    public string Motivo => string.Join(" ", Errors());

    private ResultadoStock(
        TipoError tipo,
        IReadOnlyDictionary<string, string> errores)
        : base(tipo, errores)
    {
        ProductosConProblema = Array.AsReadOnly(
            errores.Keys
                .Where(id => IdentificadorMongo.EsValido(id))
                .Distinct(StringComparer.Ordinal)
                .ToArray());
    }

    public static ResultadoStock Correcto() =>
        new(
            TipoError.Ninguno,
            new Dictionary<string, string>());

    public static ResultadoStock Rechazado(
        IReadOnlyDictionary<string, string> errores,
        TipoError tipo = TipoError.Conflicto) =>
        new(
            tipo,
            ValidarErrores(
                new Dictionary<string, string>(errores)));
}
