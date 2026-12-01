using System.Text;
using Libreria.Servicio.Ventas.Application.Models.Mensajeria;
using Libreria.Servicio.Ventas.Application.Ports.Primary;
using Libreria.Servicio.Ventas.Application.Ports.Secondary;
using Libreria.Servicio.Ventas.Infrastructure.Mensajeria;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using RabbitMQ.Client;

namespace Libreria.Servicio.Ventas.Tests.Mensajeria;

/// <summary>
/// US-144 contra el RabbitMQ real: publicador con <i>publisher confirms</i>, consumidor con confirmación
/// manual, Strategy y reintentos hasta <c>saga.dlq</c>. Cada prueba usa su propia cola y routing key.
/// </summary>
public sealed class MensajeriaRabbitMqTests : IAsyncLifetime
{
    private static readonly TimeSpan Espera = TimeSpan.FromSeconds(20);

    private readonly string _cola = $"pruebas.ventas.{Guid.NewGuid():N}";
    private readonly string _routingKey = $"prueba.{Guid.NewGuid():N}";
    private readonly RegistroDeManejo _registro = new();
    private IHost? _host;

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync()
    {
        if (_host is not null)
        {
            using (var canal = _host.Services.GetRequiredService<ConexionRabbitMq>().Obtener().CreateModel())
            {
                canal.QueueDelete(_cola);
            }

            await _host.StopAsync();
            _host.Dispose();
        }
    }

    [RabbitFact]
    public async Task Publicar_y_consumir_llega_a_la_estrategia_con_el_usuario_del_evento()
    {
        await IniciarAsync();
        var messageId = Guid.NewGuid();

        await Publicador().PublicarAsync(new MensajeSalida(
            messageId, _routingKey, MensajesDePrueba.Json(messageId.ToString(), usuarioId: 2, nombreUsuario: "vendedor")));

        var recibido = await _registro.PrimeraLlamada.Task.WaitAsync(Espera);
        Assert.Equal(messageId, recibido.MessageId);
        var llamada = Assert.Single(_registro.Llamadas);
        Assert.Equal(2, llamada.UsuarioId);
        Assert.Equal("vendedor", llamada.NombreUsuario);

        // Confirmado: la cola queda vacía y sin mensajes pendientes de confirmar.
        await EsperarAsync(() => ContarMensajes() == 0);
    }

    [RabbitFact]
    public async Task Una_estrategia_que_falla_se_reintenta_3_veces_y_el_mensaje_va_a_saga_dlq()
    {
        _registro.Lanzar = new InvalidOperationException("Falla de prueba.");
        await IniciarAsync();
        var messageId = Guid.NewGuid();

        await Publicador().PublicarAsync(new MensajeSalida(messageId, _routingKey, MensajesDePrueba.Json(messageId.ToString())));

        await EsperarAsync(() => _registro.Llamadas.Count >= TopologiaSaga.MaximoIntentos);
        var enDlq = await EsperarEnDlqAsync(messageId);
        Assert.Equal(TopologiaSaga.MaximoIntentos, _registro.Llamadas.Count);
        Assert.Equal(TopologiaSaga.MaximoIntentos - 1, Convert.ToInt32(enDlq.Headers[TopologiaSaga.CabeceraIntentos]));
    }

    [RabbitFact]
    public async Task Un_mensaje_invalido_va_a_saga_dlq_sin_llegar_a_la_estrategia()
    {
        await IniciarAsync();
        var messageId = Guid.NewGuid();

        // ventaId inválido: el sobre no pasa la validación.
        await Publicador().PublicarAsync(new MensajeSalida(messageId, _routingKey, MensajesDePrueba.Json(messageId.ToString(), ventaId: 0)));

        await EsperarEnDlqAsync(messageId);
        Assert.Empty(_registro.Llamadas);
    }

    private async Task IniciarAsync()
    {
        var builder = Host.CreateApplicationBuilder();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["RabbitMQ:Host"] = "localhost",
            ["RabbitMQ:Cola"] = _cola,
            ["RabbitMQ:SegundosEntreReconexiones"] = "1"
        });
        builder.Configuration.AddEnvironmentVariables();

        builder.Services.AddMensajeriaSaga(builder.Configuration, colaPorDefecto: _cola);
        builder.Services.AddSingleton(_registro);
        builder.Services.AgregarIdempotenciaEnMemoria();
        builder.Services.AddScoped<IUsuarioActual, UsuarioActualDesdeMensaje>();
        builder.Services.AddScoped<IManejadorEvento>(sp =>
            new ManejadorDePrueba(_routingKey, sp.GetRequiredService<IUsuarioActual>(), sp.GetRequiredService<RegistroDeManejo>()));

        _host = builder.Build();
        await _host.StartAsync();

        // El consumidor arranca en segundo plano: se espera a que la cola tenga su consumidor.
        await EsperarAsync(() => ContarConsumidores() > 0);
    }

    private IEventPublisher Publicador() => _host!.Services.GetRequiredService<IEventPublisher>();

    private uint ContarConsumidores() => Consultar(canal => canal.QueueDeclarePassive(_cola).ConsumerCount);

    private uint ContarMensajes() => Consultar(canal => canal.QueueDeclarePassive(_cola).MessageCount);

    private T Consultar<T>(Func<IModel, T> consulta)
    {
        try
        {
            using var canal = _host!.Services.GetRequiredService<ConexionRabbitMq>().Obtener().CreateModel();
            return consulta(canal);
        }
        catch (RabbitMQ.Client.Exceptions.OperationInterruptedException)
        {
            return default!;
        }
    }

    /// <summary>Busca el mensaje en <c>saga.dlq</c> y lo retira; los demás mensajes de la cola quedan donde estaban.</summary>
    private async Task<IBasicProperties> EsperarEnDlqAsync(Guid messageId)
    {
        IBasicProperties? encontrado = null;
        await EsperarAsync(() =>
        {
            using var canal = _host!.Services.GetRequiredService<ConexionRabbitMq>().Obtener().CreateModel();
            var revisados = new List<ulong>();
            while (canal.BasicGet(TopologiaSaga.ColaMensajesMuertos, autoAck: false) is { } mensaje)
            {
                if (mensaje.BasicProperties.MessageId == messageId.ToString("D"))
                {
                    canal.BasicAck(mensaje.DeliveryTag, multiple: false);
                    encontrado = mensaje.BasicProperties;
                    break;
                }

                revisados.Add(mensaje.DeliveryTag);
            }

            foreach (var etiqueta in revisados)
            {
                canal.BasicNack(etiqueta, multiple: false, requeue: true);
            }

            return encontrado is not null;
        });

        return encontrado!;
    }

    private static async Task EsperarAsync(Func<bool> condicion)
    {
        var limite = DateTime.UtcNow + Espera;
        while (!condicion())
        {
            if (DateTime.UtcNow > limite)
            {
                throw new TimeoutException("La condición no se cumplió a tiempo.");
            }

            await Task.Delay(100);
        }
    }
}
