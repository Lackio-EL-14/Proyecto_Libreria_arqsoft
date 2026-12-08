using Libreria.Servicio.Ventas.Application.Models.Mensajeria;
using Libreria.Servicio.Ventas.Application.Ports.Secondary;

namespace Libreria.Servicio.Ventas.Infrastructure.Mensajeria;

/// <summary>
/// Un lote del Outbox (US-145), sin depender de SQL ni de RabbitMQ (se prueba con dobles): publica los
/// pendientes en orden y marca cada uno; ante la primera falla cuenta el intento y corta el lote, así nunca
/// se publica un evento antes que otro guardado primero. Si RabbitMQ está caído, los eventos esperan.
/// </summary>
public sealed class ProcesadorOutbox
{
    /// <summary>Pendientes que se publican por lote.</summary>
    public const int TamanoLote = 50;

    private readonly IAlmacenOutbox _almacen;
    private readonly IEventPublisher _publicador;
    private readonly ILogger<ProcesadorOutbox> _logger;

    public ProcesadorOutbox(IAlmacenOutbox almacen, IEventPublisher publicador, ILogger<ProcesadorOutbox> logger)
    {
        _almacen = almacen;
        _publicador = publicador;
        _logger = logger;
    }

    /// <summary>Publica un lote. Devuelve cuántos eventos se publicaron.</summary>
    public async Task<int> ProcesarLoteAsync(CancellationToken cancellationToken)
    {
        var pendientes = await _almacen.ObtenerPendientesAsync(TamanoLote, cancellationToken);
        var publicados = 0;

        foreach (var pendiente in pendientes)
        {
            try
            {
                await _publicador.PublicarAsync(
                    new MensajeSalida(pendiente.MessageId, pendiente.RoutingKey, pendiente.Contenido),
                    cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception excepcion)
            {
                await _almacen.RegistrarFallaAsync(pendiente.Id, $"{excepcion.GetType().Name}: {excepcion.Message}", cancellationToken);
                _logger.LogWarning(
                    "No se pudo publicar el evento {MessageId} ({RoutingKey}), intento {Intento}: {Motivo}. Queda pendiente en el outbox.",
                    pendiente.MessageId,
                    pendiente.RoutingKey,
                    pendiente.Intentos + 1,
                    excepcion.Message);
                break;
            }

            await _almacen.MarcarPublicadoAsync(pendiente.Id, cancellationToken);
            publicados++;
            _logger.LogInformation(
                "Evento {MessageId} ({RoutingKey}) publicado desde el outbox.", pendiente.MessageId, pendiente.RoutingKey);
        }

        return publicados;
    }
}
