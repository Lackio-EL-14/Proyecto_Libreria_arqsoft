using System.Text;
using Libreria.Servicio.Ventas.Application.Models.Mensajeria;
using Libreria.Servicio.Ventas.Application.Ports.Secondary;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;

namespace Libreria.Servicio.Ventas.Infrastructure.Mensajeria;

/// <summary>
/// Adaptador de <see cref="IEventPublisher"/> sobre RabbitMQ (Singleton). Publica en <c>saga.exchange</c>
/// mensajes persistentes con <c>MessageId</c>, <c>Type</c> = routing key y <c>Timestamp</c>, y espera la
/// confirmación del broker (<i>publisher confirms</i>): si no llega, lanza y el Outbox lo reintenta.
/// </summary>
public sealed class RabbitMqEventPublisher : IEventPublisher, IDisposable
{
    private static readonly TimeSpan EsperaConfirmacion = TimeSpan.FromSeconds(5);

    private readonly ConexionRabbitMq _conexion;
    private readonly OpcionesRabbitMq _opciones;
    private readonly SemaphoreSlim _exclusion = new(1, 1);
    private IModel? _canal;

    public RabbitMqEventPublisher(ConexionRabbitMq conexion, IOptions<OpcionesRabbitMq> opciones)
    {
        _conexion = conexion;
        _opciones = opciones.Value;
    }

    public async Task PublicarAsync(MensajeSalida mensaje, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(mensaje);

        // Un IModel no admite uso concurrente: una publicación a la vez.
        await _exclusion.WaitAsync(cancellationToken);
        try
        {
            var canal = ObtenerCanal();
            var propiedades = canal.CreateBasicProperties();
            propiedades.Persistent = true;
            propiedades.MessageId = mensaje.MessageId.ToString("D");
            propiedades.Type = mensaje.RoutingKey;
            propiedades.ContentType = "application/json";
            propiedades.ContentEncoding = "utf-8";
            propiedades.Timestamp = new AmqpTimestamp(DateTimeOffset.UtcNow.ToUnixTimeSeconds());

            canal.BasicPublish(
                _opciones.Exchange,
                mensaje.RoutingKey,
                mandatory: false,
                propiedades,
                Encoding.UTF8.GetBytes(mensaje.ContenidoJson));

            canal.WaitForConfirmsOrDie(EsperaConfirmacion);
        }
        catch
        {
            // Un canal que falló no se reutiliza: el próximo intento abre otro.
            DescartarCanal();
            throw;
        }
        finally
        {
            _exclusion.Release();
        }
    }

    private IModel ObtenerCanal()
    {
        if (_canal is { IsOpen: true })
        {
            return _canal;
        }

        DescartarCanal();
        var canal = _conexion.Obtener().CreateModel();
        canal.ConfirmSelect();
        TopologiaSaga.DeclararExchanges(canal, _opciones.Exchange);
        _canal = canal;
        return canal;
    }

    private void DescartarCanal()
    {
        try
        {
            _canal?.Dispose();
        }
        catch (Exception)
        {
            // El canal ya estaba cerrado: no hay nada que liberar.
        }

        _canal = null;
    }

    public void Dispose()
    {
        DescartarCanal();
        _exclusion.Dispose();
    }
}
