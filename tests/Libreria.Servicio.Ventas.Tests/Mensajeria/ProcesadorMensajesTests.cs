using Libreria.Servicio.Ventas.Application.Ports.Primary;
using Libreria.Servicio.Ventas.Application.Ports.Secondary;
using Libreria.Servicio.Ventas.Application.Services;
using Libreria.Servicio.Ventas.Infrastructure.Mensajeria;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace Libreria.Servicio.Ventas.Tests.Mensajeria;

/// <summary>
/// US-144: qué pasa con cada mensaje recibido (sin RabbitMQ): confirmar, reintentar o mandar a
/// <c>saga.dlq</c>, y la bitácora del manejador con el usuario del evento.
/// </summary>
public sealed class ProcesadorMensajesTests
{
    private const string RoutingKey = "stock.descontado";

    [Fact]
    public async Task Un_mensaje_valido_se_confirma_y_la_estrategia_ve_al_usuario_del_evento()
    {
        var (procesador, registro) = Crear();

        var decision = await procesador.ProcesarAsync(
            RoutingKey, MensajesDePrueba.Bytes(MensajesDePrueba.Json(usuarioId: 2, nombreUsuario: "vendedor")), 0, CancellationToken.None);

        Assert.Equal(DecisionMensaje.Confirmar, decision);
        var llamada = Assert.Single(registro.Llamadas);
        Assert.Equal(2, llamada.UsuarioId);
        Assert.Equal("vendedor", llamada.NombreUsuario);
    }

    [Fact]
    public async Task Un_error_de_negocio_se_confirma_porque_reintentar_daria_lo_mismo()
    {
        var (procesador, registro) = Crear();
        registro.ErrorDeNegocio = "La venta ya fue rechazada.";

        var decision = await procesador.ProcesarAsync(RoutingKey, MensajesDePrueba.Bytes(MensajesDePrueba.Json()), 0, CancellationToken.None);

        Assert.Equal(DecisionMensaje.Confirmar, decision);
    }

    [Fact]
    public async Task Una_routing_key_desconocida_va_a_mensajes_muertos_sin_lanzar()
    {
        var (procesador, registro) = Crear();

        var decision = await procesador.ProcesarAsync("venta.inventada", MensajesDePrueba.Bytes(MensajesDePrueba.Json()), 0, CancellationToken.None);

        Assert.Equal(DecisionMensaje.MensajeMuerto, decision);
        Assert.Empty(registro.Llamadas);
    }

    [Theory]
    [InlineData("{ no es json")]
    [InlineData("""{"ventaId":4,"usuarioId":2,"fechaUtc":"2026-12-04T14:00:01Z"}""")]
    [InlineData("""{"messageId":"8a7b6c5d-4e3f-4a1b-8c9d-0e1f2a3b4c5d","ventaId":4,"usuarioId":0,"fechaUtc":"2026-12-04T14:00:01Z"}""")]
    public async Task Un_mensaje_invalido_va_a_mensajes_muertos_sin_llegar_a_la_estrategia(string json)
    {
        var (procesador, registro) = Crear();

        var decision = await procesador.ProcesarAsync(RoutingKey, MensajesDePrueba.Bytes(json), 0, CancellationToken.None);

        Assert.Equal(DecisionMensaje.MensajeMuerto, decision);
        Assert.Empty(registro.Llamadas);
    }

    [Fact]
    public async Task Bytes_que_no_son_UTF8_van_a_mensajes_muertos()
    {
        var (procesador, _) = Crear();

        var decision = await procesador.ProcesarAsync(RoutingKey, new byte[] { 0xC3, 0x28 }, 0, CancellationToken.None);

        Assert.Equal(DecisionMensaje.MensajeMuerto, decision);
    }

    [Theory]
    [InlineData(0, DecisionMensaje.Reintentar)]
    [InlineData(1, DecisionMensaje.Reintentar)]
    [InlineData(2, DecisionMensaje.MensajeMuerto)]
    public async Task Una_excepcion_se_reintenta_hasta_el_tercer_intento(int intentosPrevios, DecisionMensaje esperada)
    {
        var (procesador, registro) = Crear();
        registro.Lanzar = new InvalidOperationException("La base de datos no responde.");

        var decision = await procesador.ProcesarAsync(RoutingKey, MensajesDePrueba.Bytes(MensajesDePrueba.Json()), intentosPrevios, CancellationToken.None);

        Assert.Equal(esperada, decision);
    }

    [Fact]
    public async Task Cada_mensaje_tiene_su_propio_scope_y_su_propio_usuario()
    {
        var (procesador, registro) = Crear();

        await procesador.ProcesarAsync(RoutingKey, MensajesDePrueba.Bytes(MensajesDePrueba.Json(usuarioId: 1, nombreUsuario: "admin")), 0, CancellationToken.None);
        await procesador.ProcesarAsync(RoutingKey, MensajesDePrueba.Bytes(MensajesDePrueba.Json(usuarioId: 2, nombreUsuario: "vendedor")), 0, CancellationToken.None);

        Assert.Equal([1, 2], registro.Llamadas.Select(llamada => llamada.UsuarioId));
    }

    [Fact]
    public async Task Un_mensaje_duplicado_se_confirma_sin_volver_a_procesarse()
    {
        var (procesador, registro) = Crear();
        var json = MensajesDePrueba.Json();

        var primera = await procesador.ProcesarAsync(RoutingKey, MensajesDePrueba.Bytes(json), 0, CancellationToken.None);
        var segunda = await procesador.ProcesarAsync(RoutingKey, MensajesDePrueba.Bytes(json), 0, CancellationToken.None);

        Assert.Equal(DecisionMensaje.Confirmar, primera);
        Assert.Equal(DecisionMensaje.Confirmar, segunda);
        Assert.Single(registro.Llamadas);
    }

    [Fact]
    public async Task Un_error_de_negocio_no_registra_el_mensaje_y_una_nueva_entrega_vuelve_a_procesarlo()
    {
        var (procesador, registro, almacen) = CrearConAlmacen();
        registro.ErrorDeNegocio = "La venta ya fue rechazada.";
        var json = MensajesDePrueba.Json();

        await procesador.ProcesarAsync(RoutingKey, MensajesDePrueba.Bytes(json), 0, CancellationToken.None);
        Assert.Empty(almacen.Confirmados);

        registro.ErrorDeNegocio = null;
        await procesador.ProcesarAsync(RoutingKey, MensajesDePrueba.Bytes(json), 0, CancellationToken.None);

        Assert.Equal(2, registro.Llamadas.Count);
        Assert.Single(almacen.Confirmados);
    }

    [Fact]
    public async Task Una_excepcion_no_registra_el_mensaje_para_que_el_reintento_lo_procese()
    {
        var (procesador, registro, almacen) = CrearConAlmacen();
        registro.Lanzar = new InvalidOperationException("La base de datos no responde.");
        var json = MensajesDePrueba.Json();

        Assert.Equal(DecisionMensaje.Reintentar, await procesador.ProcesarAsync(RoutingKey, MensajesDePrueba.Bytes(json), 0, CancellationToken.None));
        Assert.Empty(almacen.Confirmados);

        registro.Lanzar = null;
        Assert.Equal(DecisionMensaje.Confirmar, await procesador.ProcesarAsync(RoutingKey, MensajesDePrueba.Bytes(json), 1, CancellationToken.None));
        Assert.Single(almacen.Confirmados);
    }

    [Fact]
    public async Task Un_mensaje_invalido_o_sin_estrategia_no_se_registra()
    {
        var (procesador, _, almacen) = CrearConAlmacen();

        await procesador.ProcesarAsync("venta.inventada", MensajesDePrueba.Bytes(MensajesDePrueba.Json()), 0, CancellationToken.None);
        await procesador.ProcesarAsync(RoutingKey, MensajesDePrueba.Bytes("{ no es json"), 0, CancellationToken.None);

        Assert.Empty(almacen.Confirmados);
    }

    private static (ProcesadorMensajes Procesador, RegistroDeManejo Registro) Crear()
    {
        var (procesador, registro, _) = CrearConAlmacen();
        return (procesador, registro);
    }

    private static (ProcesadorMensajes Procesador, RegistroDeManejo Registro, AlmacenIdempotenciaEnMemoria Almacen) CrearConAlmacen()
    {
        var registro = new RegistroDeManejo();
        var servicios = new ServiceCollection();
        servicios.AddSingleton(registro);
        servicios.AgregarIdempotenciaEnMemoria();
        servicios.AddScoped<ContextoMensaje>();
        servicios.AddScoped<IUsuarioActual, UsuarioActualDesdeMensaje>();
        servicios.AddScoped<DespachadorEventos>();
        servicios.AddScoped<IManejadorEvento>(sp =>
            new ManejadorDePrueba(RoutingKey, sp.GetRequiredService<IUsuarioActual>(), sp.GetRequiredService<RegistroDeManejo>()));

        var proveedor = servicios.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
        return (
            new ProcesadorMensajes(proveedor.GetRequiredService<IServiceScopeFactory>(), NullLogger<ProcesadorMensajes>.Instance),
            registro,
            proveedor.GetRequiredService<AlmacenIdempotenciaEnMemoria>());
    }
}
