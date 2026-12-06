using Libreria.Servicio.Productos.Application.Abstractions;
using Libreria.Servicio.Productos.Application.Mensajeria;

namespace Libreria.Servicio.Productos.Infrastructure.Mensajeria;

/// <summary>Registro de la mensajería de la saga con una línea en <c>Program.cs</c>.</summary>
public static class MensajeriaExtensions
{
    /// <summary>
    /// Publicador (Singleton), despachador Strategy, contexto del mensaje y Outbox (Scoped), consumidor y
    /// publicador del Outbox (<c>BackgroundService</c>). Los manejadores los registra cada caso con
    /// <c>services.AddScoped&lt;IManejadorEvento, MiManejador&gt;()</c>.
    /// </summary>
    public static IServiceCollection AddMensajeriaSaga(
        this IServiceCollection services,
        IConfiguration configuration,
        string colaPorDefecto)
    {
        var seccion = configuration.GetSection(OpcionesRabbitMq.Seccion);
        services.Configure<OpcionesRabbitMq>(seccion);
        services.PostConfigure<OpcionesRabbitMq>(opciones =>
        {
            if (string.IsNullOrWhiteSpace(opciones.Cola))
            {
                opciones.Cola = colaPorDefecto;
            }
        });

        services.AddSingleton<ConexionRabbitMq>();
        services.AddSingleton<IEventPublisher, RabbitMqEventPublisher>();
        services.AddScoped<ContextoMensaje>();
        services.AddScoped<DespachadorEventos>();
        services.AddSingleton<ProcesadorMensajes>();

        // Outbox (US-145): el caso de uso guarda el evento en su transacción de Mongo (necesita SesionMongo,
        // registrada con AddUnidadDeTrabajoMongo) y el PublicadorOutbox lo publica cada 2 s.
        services.AddScoped<IOutbox, OutboxMongo>();
        services.AddScoped<IAlmacenOutbox, AlmacenOutboxMongo>();
        services.AddScoped<ProcesadorOutbox>();

        // Idempotencia (US-146): MessageId de cada mensaje consumido, en la misma transacción que su cambio.
        services.AddScoped<IMensajesProcesados, MensajesProcesadosMongo>();

        if (seccion.GetValue(nameof(OpcionesRabbitMq.ConsumidorHabilitado), true))
        {
            services.AddHostedService<ConsumidorRabbitMq>();
        }

        if (seccion.GetValue(nameof(OpcionesRabbitMq.PublicadorOutboxHabilitado), true))
        {
            services.AddHostedService<PublicadorOutbox>();
        }

        return services;
    }
}
