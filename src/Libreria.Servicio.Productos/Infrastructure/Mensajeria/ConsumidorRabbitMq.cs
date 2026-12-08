using Libreria.Servicio.Productos.Application.Abstractions;
using Libreria.Servicio.Productos.Application.Mensajeria;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace Libreria.Servicio.Productos.Infrastructure.Mensajeria;

/// <summary>
/// Consumidor de la cola del servicio (<c>BackgroundService</c>, US-144):
/// <list type="bullet">
/// <item>se conecta a RabbitMQ y, si no está disponible, reintenta sin tumbar el servicio;</item>
/// <item>declara la topología y enlaza la cola con las routing keys de los manejadores registrados
/// (agregar un evento es agregar una clase: también su binding);</item>
/// <item><i>prefetch</i> 10 y confirmación <b>manual</b> después de que el manejador terminó (y commiteó);</item>
/// <item>aplica la decisión de <see cref="ProcesadorMensajes"/>: confirmar, reintentar o mandar a <c>saga.dlq</c>.</item>
/// </list>
/// </summary>
public sealed class ConsumidorRabbitMq : BackgroundService
{
    private readonly ConexionRabbitMq _conexion;
    private readonly ProcesadorMensajes _procesador;
    private readonly IServiceScopeFactory _scopes;
    private readonly OpcionesRabbitMq _opciones;
    private readonly ILogger<ConsumidorRabbitMq> _logger;
    private IModel? _canal;
    private CancellationToken _detener;

    public ConsumidorRabbitMq(
        ConexionRabbitMq conexion,
        ProcesadorMensajes procesador,
        IServiceScopeFactory scopes,
        IOptions<OpcionesRabbitMq> opciones,
        ILogger<ConsumidorRabbitMq> logger)
    {
        _conexion = conexion;
        _procesador = procesador;
        _scopes = scopes;
        _opciones = opciones.Value;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _detener = stoppingToken;

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await IniciarAsync(stoppingToken);
                break;
            }
            catch (Exception excepcion) when (excepcion is not OperationCanceledException)
            {
                _logger.LogWarning(
                    "RabbitMQ no está disponible ({Motivo}); se reintenta en {Segundos} s.",
                    excepcion.Message,
                    _opciones.SegundosEntreReconexiones);
                await EsperarAsync(TimeSpan.FromSeconds(_opciones.SegundosEntreReconexiones), stoppingToken);
            }
        }

        // La conexión se recupera sola (automatic recovery); el servicio solo espera a que lo detengan.
        await EsperarAsync(Timeout.InfiniteTimeSpan, stoppingToken);
    }

    private async Task IniciarAsync(CancellationToken cancellationToken)
    {
        IReadOnlyCollection<string> routingKeys;
        await using (var scope = _scopes.CreateAsyncScope())
        {
            routingKeys = scope.ServiceProvider.GetRequiredService<DespachadorEventos>().RoutingKeys;

            // Idempotencia (US-146): índices de MensajesProcesados antes de consumir (en Mongo no se pueden
            // crear dentro de la transacción del mensaje).
            await scope.ServiceProvider.GetRequiredService<IMensajesProcesados>().PrepararAsync(cancellationToken);
        }

        var canal = _conexion.Obtener().CreateModel();
        TopologiaSaga.DeclararExchanges(canal, _opciones.Exchange);
        TopologiaSaga.DeclararCola(canal, _opciones.Exchange, _opciones.Cola, routingKeys);
        canal.BasicQos(prefetchSize: 0, prefetchCount: _opciones.Prefetch, global: false);

        var consumidor = new AsyncEventingBasicConsumer(canal);
        consumidor.Received += AlRecibirAsync;
        canal.BasicConsume(_opciones.Cola, autoAck: false, consumidor);
        _canal = canal;

        _logger.LogInformation(
            "Consumiendo {Cola} (bindings: {RoutingKeys}).",
            _opciones.Cola,
            routingKeys.Count == 0 ? "ninguno todavía" : string.Join(", ", routingKeys));
    }

    private async Task AlRecibirAsync(object remitente, BasicDeliverEventArgs entrega)
    {
        var canal = _canal!;
        var cuerpo = entrega.Body.ToArray();

        try
        {
            var decision = await _procesador.ProcesarAsync(
                entrega.RoutingKey,
                cuerpo,
                LeerIntentos(entrega.BasicProperties),
                _detener);

            switch (decision)
            {
                case DecisionMensaje.Confirmar:
                    canal.BasicAck(entrega.DeliveryTag, multiple: false);
                    break;
                case DecisionMensaje.Reintentar:
                    Republicar(canal, entrega, cuerpo);
                    canal.BasicAck(entrega.DeliveryTag, multiple: false);
                    break;
                default:
                    canal.BasicNack(entrega.DeliveryTag, multiple: false, requeue: false);
                    break;
            }
        }
        catch (OperationCanceledException) when (_detener.IsCancellationRequested)
        {
            // El servicio se detiene: el mensaje sin confirmar vuelve a la cola.
        }
        catch (Exception excepcion)
        {
            _logger.LogError(excepcion, "Error al confirmar el mensaje {RoutingKey}; RabbitMQ lo volverá a entregar.", entrega.RoutingKey);
        }
    }

    /// <summary>Vuelve a publicar el mensaje con <c>x-intentos</c> + 1 (mismas propiedades y routing key).</summary>
    private void Republicar(IModel canal, BasicDeliverEventArgs entrega, byte[] cuerpo)
    {
        var original = entrega.BasicProperties;
        var propiedades = canal.CreateBasicProperties();
        propiedades.Persistent = true;
        propiedades.MessageId = original.MessageId;
        propiedades.Type = original.Type;
        propiedades.ContentType = original.ContentType;
        propiedades.ContentEncoding = original.ContentEncoding;
        propiedades.Timestamp = original.Timestamp;
        propiedades.Headers = new Dictionary<string, object>
        {
            [TopologiaSaga.CabeceraIntentos] = LeerIntentos(original) + 1
        };

        canal.BasicPublish(entrega.Exchange, entrega.RoutingKey, mandatory: false, propiedades, cuerpo);
    }

    private static int LeerIntentos(IBasicProperties? propiedades) =>
        propiedades?.Headers is { } cabeceras
        && cabeceras.TryGetValue(TopologiaSaga.CabeceraIntentos, out var valor)
            ? valor switch
            {
                int entero => entero,
                long largo => (int)largo,
                byte[] texto when int.TryParse(System.Text.Encoding.UTF8.GetString(texto), out var leido) => leido,
                _ => 0
            }
            : 0;

    private static async Task EsperarAsync(TimeSpan espera, CancellationToken cancellationToken)
    {
        try
        {
            await Task.Delay(espera, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            // Se detiene el servicio.
        }
    }

    public override void Dispose()
    {
        try
        {
            _canal?.Dispose();
        }
        catch (Exception)
        {
            // El canal ya estaba cerrado.
        }

        base.Dispose();
    }
}
