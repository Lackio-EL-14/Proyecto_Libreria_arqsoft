using Libreria.Servicio.Productos.Application.Abstractions;
using Libreria.Servicio.Productos.Application.Mensajeria;

namespace Libreria.Servicio.Productos.Infrastructure.Mensajeria;

/// <summary>Registro de la mensajería de la saga con una línea en <c>Program.cs</c>.</summary>
public static class MensajeriaExtensions
{
    /// <summary>
    /// Publicador (Singleton), despachador Strategy y contexto del mensaje (Scoped) y consumidor
    /// (<c>BackgroundService</c>). Los manejadores los registra cada caso con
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

        if (seccion.GetValue(nameof(OpcionesRabbitMq.ConsumidorHabilitado), true))
        {
            services.AddHostedService<ConsumidorRabbitMq>();
        }

        return services;
    }
}
