using System.Text.Json;
using Libreria.Servicio.Productos.Application.Mensajeria.Eventos;
using Libreria.Servicio.Productos.Domain;

namespace Libreria.Servicio.Productos.Application.Mensajeria.Manejadores;

/// <summary>
/// Lee y valida los campos específicos de los
/// eventos de venta y anulación.
/// </summary>
internal static class LectorLineasVenta
{
    internal static IReadOnlyList<LineaEvento> Leer(
        MensajeSaga mensaje)
    {
        var cuerpo = mensaje.Leer<JsonElement>();

        if (!cuerpo.TryGetProperty("lineas", out var lineas) ||
            lineas.ValueKind != JsonValueKind.Array ||
            lineas.GetArrayLength() == 0)
        {
            throw new JsonException(
                "El evento debe contener un arreglo de líneas no vacío.");
        }

        var resultado = new List<LineaEvento>();

        foreach (var linea in lineas.EnumerateArray())
        {
            if (linea.ValueKind != JsonValueKind.Object ||
                !linea.TryGetProperty("productoId", out var id) ||
                id.ValueKind != JsonValueKind.String ||
                !IdentificadorMongo.EsValido(id.GetString()))
            {
                throw new JsonException(
                    "El evento contiene un productoId inválido.");
            }

            if (!linea.TryGetProperty("cantidad", out var cantidad) ||
                cantidad.ValueKind != JsonValueKind.Number ||
                !cantidad.TryGetInt32(out var unidades) ||
                unidades <= 0)
            {
                throw new JsonException(
                    "La cantidad de una línea debe ser un entero positivo.");
            }

            resultado.Add(new LineaEvento(
                id.GetString()!,
                unidades));
        }

        return resultado;
    }
}
