using System.Text;
using Libreria.Servicio.Ventas.Application.Models.Mensajeria;
using Libreria.Servicio.Ventas.Application.Services;

namespace Libreria.Servicio.Ventas.Infrastructure.Mensajeria;

/// <summary>Qué hacer con un mensaje después de procesarlo.</summary>
public enum DecisionMensaje
{
    /// <summary>Se procesó (con éxito o con un error de negocio que no mejora reintentando): <c>BasicAck</c>.</summary>
    Confirmar,

    /// <summary>Falló algo inesperado y quedan intentos: se vuelve a publicar con <c>x-intentos</c> + 1.</summary>
    Reintentar,

    /// <summary>Mensaje inválido, sin estrategia o sin intentos: <c>BasicNack</c> sin reencolar → <c>saga.dlq</c>.</summary>
    MensajeMuerto
}

/// <summary>
/// Decide qué pasa con cada mensaje recibido, sin depender de RabbitMQ (se prueba sin broker): crea un
/// <i>scope</i> por mensaje, valida el sobre, deja el mensaje en <see cref="ContextoMensaje"/> (bitácora) y
/// delega en el <see cref="DespachadorEventos"/> (Strategy). El mensaje viene de afuera: se trata como dato.
/// </summary>
public sealed class ProcesadorMensajes
{
    private readonly IServiceScopeFactory _scopes;
    private readonly ILogger<ProcesadorMensajes> _logger;

    public ProcesadorMensajes(IServiceScopeFactory scopes, ILogger<ProcesadorMensajes> logger)
    {
        _scopes = scopes;
        _logger = logger;
    }

    /// <param name="routingKey">Routing key con la que llegó el mensaje.</param>
    /// <param name="cuerpo">Bytes del cuerpo (JSON UTF-8).</param>
    /// <param name="intentosPrevios">Valor de la cabecera <c>x-intentos</c> (0 en el primer envío).</param>
    public async Task<DecisionMensaje> ProcesarAsync(
        string routingKey,
        ReadOnlyMemory<byte> cuerpo,
        int intentosPrevios,
        CancellationToken cancellationToken)
    {
        // Se decodifica antes de cualquier await: el buffer del broker no se conserva.
        var contenido = DecodificarUtf8(cuerpo);

        await using var scope = _scopes.CreateAsyncScope();
        var despachador = scope.ServiceProvider.GetRequiredService<DespachadorEventos>();

        if (!despachador.TieneManejador(routingKey))
        {
            _logger.LogWarning(
                "Mensaje descartado a saga.dlq: no hay manejador para la routing key {RoutingKey}.", routingKey);
            return DecisionMensaje.MensajeMuerto;
        }

        var lectura = MensajeSaga.Crear(routingKey, contenido);
        if (lectura.IsError)
        {
            _logger.LogWarning(
                "Mensaje {RoutingKey} descartado a saga.dlq por inválido: {Motivo}",
                routingKey,
                string.Join(" ", lectura.Errors()));
            return DecisionMensaje.MensajeMuerto;
        }

        var mensaje = lectura.Valor;
        scope.ServiceProvider.GetRequiredService<ContextoMensaje>().Establecer(mensaje);

        try
        {
            var resultado = await despachador.DespacharAsync(mensaje, cancellationToken);
            if (resultado.IsError)
            {
                // Error de negocio (transición inválida, venta inexistente): reintentar daría lo mismo.
                _logger.LogWarning(
                    "Mensaje {MessageId} ({RoutingKey}) de la venta {VentaId} procesado con error de negocio: {Motivo}",
                    mensaje.MessageId,
                    routingKey,
                    mensaje.VentaId,
                    string.Join(" ", resultado.Errors()));
            }
            else
            {
                _logger.LogInformation(
                    "Mensaje {MessageId} ({RoutingKey}) de la venta {VentaId} procesado.",
                    mensaje.MessageId,
                    routingKey,
                    mensaje.VentaId);
            }

            return DecisionMensaje.Confirmar;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception excepcion)
        {
            var intento = intentosPrevios + 1;
            if (intento >= TopologiaSaga.MaximoIntentos)
            {
                _logger.LogError(
                    excepcion,
                    "Mensaje {MessageId} ({RoutingKey}) falló {Intentos} veces: va a saga.dlq.",
                    mensaje.MessageId,
                    routingKey,
                    intento);
                return DecisionMensaje.MensajeMuerto;
            }

            _logger.LogWarning(
                excepcion,
                "Mensaje {MessageId} ({RoutingKey}) falló (intento {Intento} de {Maximo}): se reintenta.",
                mensaje.MessageId,
                routingKey,
                intento,
                TopologiaSaga.MaximoIntentos);
            return DecisionMensaje.Reintentar;
        }
    }

    private static string? DecodificarUtf8(ReadOnlyMemory<byte> cuerpo)
    {
        try
        {
            return new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true)
                .GetString(cuerpo.Span);
        }
        catch (DecoderFallbackException)
        {
            return null;
        }
    }
}
