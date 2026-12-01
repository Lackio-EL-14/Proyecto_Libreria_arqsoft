namespace Libreria.Servicio.Productos.Infrastructure.Mensajeria;

/// <summary>
/// Sección <c>RabbitMQ</c> de la configuración (docs/contratos/eventos.md, §1). <see cref="User"/> y
/// <see cref="Password"/> llegan por el entorno (<c>RabbitMQ__User</c>, <c>RabbitMQ__Password</c>, desde .env);
/// nunca se escriben en appsettings.
/// </summary>
public sealed class OpcionesRabbitMq
{
    public const string Seccion = "RabbitMQ";

    public string Host { get; set; } = "localhost";

    public int Port { get; set; } = 5672;

    public string VirtualHost { get; set; } = "/";

    public string? User { get; set; }

    public string? Password { get; set; }

    /// <summary>Exchange <i>topic</i> de la saga.</summary>
    public string Exchange { get; set; } = TopologiaSaga.ExchangePorDefecto;

    /// <summary>Cola de este servicio (<c>productos.queue</c>).</summary>
    public string Cola { get; set; } = string.Empty;

    /// <summary>Mensajes que el consumidor procesa a la vez sin confirmar (<i>prefetch</i>).</summary>
    public ushort Prefetch { get; set; } = 10;

    /// <summary>En las pruebas de la API se apaga para no intentar conectarse a RabbitMQ.</summary>
    public bool ConsumidorHabilitado { get; set; } = true;

    /// <summary>El <c>PublicadorOutbox</c> (US-145); en las pruebas de la API se apaga.</summary>
    public bool PublicadorOutboxHabilitado { get; set; } = true;

    /// <summary>Espera entre intentos de conexión cuando RabbitMQ no está disponible.</summary>
    public int SegundosEntreReconexiones { get; set; } = 5;
}
