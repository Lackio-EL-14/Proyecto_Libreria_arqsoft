using Microsoft.Extensions.Options;
using RabbitMQ.Client;

namespace Libreria.Servicio.Productos.Infrastructure.Mensajeria;

/// <summary>
/// Una sola conexión a RabbitMQ por proceso (Singleton por DI), compartida por el publicador y el
/// consumidor, cada uno con su propio canal. Se crea la primera vez que se pide y se recupera sola
/// si el broker se reinicia (<i>automatic recovery</i>).
/// </summary>
public sealed class ConexionRabbitMq : IDisposable
{
    private readonly OpcionesRabbitMq _opciones;
    private readonly object _bloqueo = new();
    private IConnection? _conexion;

    public ConexionRabbitMq(IOptions<OpcionesRabbitMq> opciones)
    {
        _opciones = opciones.Value;
    }

    /// <summary>La conexión abierta; si todavía no existe, la crea (lanza si RabbitMQ no responde).</summary>
    public IConnection Obtener()
    {
        lock (_bloqueo)
        {
            if (_conexion is { IsOpen: true })
            {
                return _conexion;
            }

            _conexion?.Dispose();
            _conexion = CrearFabrica().CreateConnection();
            return _conexion;
        }
    }

    private ConnectionFactory CrearFabrica()
    {
        if (string.IsNullOrWhiteSpace(_opciones.User) || string.IsNullOrWhiteSpace(_opciones.Password))
        {
            throw new InvalidOperationException(
                "Faltan las credenciales de RabbitMQ: defina RabbitMQ__User y RabbitMQ__Password (RABBITMQ_USUARIO y RABBITMQ_PASSWORD en .env).");
        }

        return new ConnectionFactory
        {
            HostName = _opciones.Host,
            Port = _opciones.Port,
            VirtualHost = _opciones.VirtualHost,
            UserName = _opciones.User,
            Password = _opciones.Password,
            ClientProvidedName = $"Libreria.Servicio.Productos ({Environment.MachineName})",
            DispatchConsumersAsync = true,
            AutomaticRecoveryEnabled = true,
            TopologyRecoveryEnabled = true,
            NetworkRecoveryInterval = TimeSpan.FromSeconds(5)
        };
    }

    public void Dispose()
    {
        lock (_bloqueo)
        {
            _conexion?.Dispose();
            _conexion = null;
        }
    }
}
