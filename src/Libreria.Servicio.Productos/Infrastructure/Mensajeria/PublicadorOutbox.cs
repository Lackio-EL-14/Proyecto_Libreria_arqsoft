namespace Libreria.Servicio.Productos.Infrastructure.Mensajeria;

/// <summary>
/// <c>BackgroundService</c> del patrón Outbox (US-145): cada 2 s publica los eventos pendientes de la
/// colección <c>outbox</c> (un <i>scope</i> por lote). Si un lote se publica completo, sigue enseguida con el
/// siguiente; si algo falla (RabbitMQ o la BD caídos), espera y vuelve a intentar sin detener el servicio.
/// </summary>
public sealed class PublicadorOutbox : BackgroundService
{
    private static readonly TimeSpan Intervalo = TimeSpan.FromSeconds(2);

    private readonly IServiceScopeFactory _scopes;
    private readonly ILogger<PublicadorOutbox> _logger;

    public PublicadorOutbox(IServiceScopeFactory scopes, ILogger<PublicadorOutbox> logger)
    {
        _scopes = scopes;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            var publicados = 0;
            try
            {
                await using var scope = _scopes.CreateAsyncScope();
                publicados = await scope.ServiceProvider.GetRequiredService<ProcesadorOutbox>().ProcesarLoteAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception excepcion)
            {
                _logger.LogWarning("No se pudo leer el outbox ({Motivo}); se reintenta en 2 s.", excepcion.Message);
            }

            // Lote completo: puede haber más pendientes, se sigue sin esperar.
            if (publicados < ProcesadorOutbox.TamanoLote)
            {
                try
                {
                    await Task.Delay(Intervalo, stoppingToken);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
            }
        }
    }
}
