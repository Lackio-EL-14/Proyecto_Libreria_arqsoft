using System.Text.Json;
using Libreria.Servicio.Productos.Domain;

namespace Libreria.Servicio.Productos.Application.Mensajeria;

/// <summary>
/// Sobre validado de un evento de la saga (docs/contratos/eventos.md, §3). Lleva los campos comunes
/// a todos los eventos y el JSON completo para que cada manejador lea sus campos propios
/// (<c>lineas</c>, <c>motivo</c>, <c>productosConProblema</c>…). No conoce RabbitMQ.
/// </summary>
public sealed class MensajeSaga
{
    private static readonly JsonSerializerOptions OpcionesJson = new(JsonSerializerDefaults.Web);

    private MensajeSaga(
        Guid messageId,
        string routingKey,
        int ventaId,
        int usuarioId,
        string nombreUsuario,
        DateTime fechaUtc,
        string contenidoJson)
    {
        MessageId = messageId;
        RoutingKey = routingKey;
        VentaId = ventaId;
        UsuarioId = usuarioId;
        NombreUsuario = nombreUsuario;
        FechaUtc = fechaUtc;
        ContenidoJson = contenidoJson;
    }

    /// <summary>Id único del mensaje (idempotencia del consumidor, US-146).</summary>
    public Guid MessageId { get; }

    public string RoutingKey { get; }

    /// <summary>Id puro de la venta (correlación de la saga).</summary>
    public int VentaId { get; }

    /// <summary>Id puro, en el MS Usuarios, de quien inició la operación: va a la bitácora.</summary>
    public int UsuarioId { get; }

    public string NombreUsuario { get; }

    public DateTime FechaUtc { get; }

    /// <summary>El cuerpo completo, tal como llegó.</summary>
    public string ContenidoJson { get; }

    /// <summary>Lee el cuerpo como <typeparamref name="T"/> (campos propios del evento, en camelCase).</summary>
    public T? Leer<T>() => JsonSerializer.Deserialize<T>(ContenidoJson, OpcionesJson);

    /// <summary>
    /// Valida el mensaje que llegó de afuera y lo trata como dato: JSON bien formado y campos comunes
    /// presentes y con formato correcto. Cualquier falla vuelve como <see cref="Result"/>, nunca como excepción.
    /// </summary>
    public static Result<MensajeSaga> Crear(string? routingKey, string? contenidoJson)
    {
        if (string.IsNullOrWhiteSpace(routingKey))
        {
            return Result<MensajeSaga>.Error("El mensaje no tiene routing key.");
        }

        if (string.IsNullOrWhiteSpace(contenidoJson))
        {
            return Result<MensajeSaga>.Error("El mensaje está vacío.");
        }

        try
        {
            using var documento = JsonDocument.Parse(contenidoJson);
            var raiz = documento.RootElement;
            if (raiz.ValueKind != JsonValueKind.Object)
            {
                return Result<MensajeSaga>.Error("El mensaje no es un objeto JSON.");
            }

            if (!LeerGuid(raiz, "messageId", out var messageId))
            {
                return Result<MensajeSaga>.Error("El mensaje no tiene un messageId válido.");
            }

            if (!LeerEnteroPositivo(raiz, "ventaId", out var ventaId))
            {
                return Result<MensajeSaga>.Error("El mensaje no tiene un ventaId válido.");
            }

            if (!LeerEnteroPositivo(raiz, "usuarioId", out var usuarioId))
            {
                return Result<MensajeSaga>.Error("El mensaje no tiene un usuarioId válido.");
            }

            var nombreUsuario = raiz.TryGetProperty("nombreUsuario", out var nombre) && nombre.ValueKind == JsonValueKind.String
                ? (nombre.GetString() ?? string.Empty).Trim()
                : string.Empty;

            if (!raiz.TryGetProperty("fechaUtc", out var fecha) || !fecha.TryGetDateTime(out var fechaUtc))
            {
                return Result<MensajeSaga>.Error("El mensaje no tiene una fechaUtc válida.");
            }

            return Result<MensajeSaga>.Exito(new MensajeSaga(
                messageId,
                routingKey.Trim(),
                ventaId,
                usuarioId,
                nombreUsuario,
                fechaUtc.ToUniversalTime(),
                contenidoJson));
        }
        catch (JsonException)
        {
            return Result<MensajeSaga>.Error("El mensaje no es un JSON válido.");
        }
    }

    private static bool LeerGuid(JsonElement raiz, string campo, out Guid valor)
    {
        valor = Guid.Empty;
        return raiz.TryGetProperty(campo, out var propiedad)
            && propiedad.ValueKind == JsonValueKind.String
            && Guid.TryParse(propiedad.GetString(), out valor)
            && valor != Guid.Empty;
    }

    private static bool LeerEnteroPositivo(JsonElement raiz, string campo, out int valor)
    {
        valor = 0;
        return raiz.TryGetProperty(campo, out var propiedad)
            && propiedad.ValueKind == JsonValueKind.Number
            && propiedad.TryGetInt32(out valor)
            && valor > 0;
    }
}
