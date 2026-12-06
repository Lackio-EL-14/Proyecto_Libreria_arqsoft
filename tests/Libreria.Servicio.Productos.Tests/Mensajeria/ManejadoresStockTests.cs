using System.Text.Json;
using System.Text.Json.Nodes;
using Libreria.Servicio.Productos.Application.Abstractions;
using Libreria.Servicio.Productos.Application.Mensajeria;
using Libreria.Servicio.Productos.Application.Mensajeria.Eventos;
using Libreria.Servicio.Productos.Application.Mensajeria.Manejadores;
using Libreria.Servicio.Productos.Application.UseCases.Stock;
using Libreria.Servicio.Productos.Domain;
using Libreria.Servicio.Productos.Tests.Fakes;

namespace Libreria.Servicio.Productos.Tests.Mensajeria;

public sealed class ManejadoresStockTests
{
    private const string Cuaderno = "6750d0000000000000000001";
    private const string Libro = "6750d0000000000000000003";
    private const string Inexistente = "ffffffffffffffffffffffff";

    private static EntornoStockFalso CrearEntorno(
        bool anulacion = false)
    {
        var entorno = new EntornoStockFalso
        {
            UsuarioId = anulacion ? 1 : 2
        };

        entorno.Agregar(Cuaderno, "Cuaderno Espiral", 150);
        entorno.Agregar(Libro, "Libro Matemáticas", 40);

        return entorno;
    }

    private static DespachadorEventos CrearDespachador(
        EntornoStockFalso entorno,
        OutboxFalso outbox)
    {
        var descontar = new DescontarStockVentaUseCase(
            entorno, entorno, entorno, entorno);

        var restaurar = new RestaurarStockVentaUseCase(
            entorno, entorno, entorno, entorno);

        return new DespachadorEventos(
        [
            new VentaRegistradaManejador(
                new ProcesarVentaRegistradaUseCase(
                    descontar, entorno, outbox, entorno)),

            new VentaAnulacionSolicitadaManejador(
                new ProcesarVentaAnulacionUseCase(
                    restaurar, entorno, outbox, entorno))
        ]);
    }

    private static MensajeSaga CrearMensaje(
        bool anulacion,
        IReadOnlyList<LineaEvento> lineas)
    {
        var messageId = Guid.NewGuid();
        var fecha = DateTime.UtcNow;

        var salida = anulacion
            ? MensajeSalida.Crear(
                RoutingKeysSaga.VentaAnulacionSolicitada,
                new VentaAnulacionSolicitada(
                    messageId, 4, 1, "admin", fecha, lineas))
            : MensajeSalida.Crear(
                RoutingKeysSaga.VentaRegistrada,
                new VentaRegistrada(
                    messageId, 4, 2, "vendedor", fecha, lineas));

        return MensajeSaga.Crear(
            salida.RoutingKey,
            salida.ContenidoJson).Valor;
    }

    private static JsonElement VerificarRespuesta(
        OutboxFalso outbox,
        MensajeSaga entrada,
        string routingKey)
    {
        var salida = Assert.Single(outbox.Mensajes);

        Assert.Equal(routingKey, salida.RoutingKey);
        Assert.NotEqual(Guid.Empty, salida.MessageId);
        Assert.NotEqual(entrada.MessageId, salida.MessageId);

        var lectura = MensajeSaga.Crear(
            salida.RoutingKey,
            salida.ContenidoJson);

        Assert.True(lectura.IsSuccess);
        Assert.Equal(entrada.VentaId, lectura.Valor.VentaId);
        Assert.Equal(entrada.UsuarioId, lectura.Valor.UsuarioId);
        Assert.Equal(
            entrada.NombreUsuario,
            lectura.Valor.NombreUsuario);

        Assert.Equal(salida.MessageId, lectura.Valor.MessageId);

        using var documento = JsonDocument.Parse(
            salida.ContenidoJson);

        return documento.RootElement.Clone();
    }

    [Fact]
    public async Task Venta_registrada_descuenta_y_guarda_respuesta()
    {
        var entorno = CrearEntorno();
        var outbox = new OutboxFalso(entorno);
        var despachador = CrearDespachador(entorno, outbox);

        var mensaje = CrearMensaje(false,
        [
            new(Cuaderno, 10),
            new(Libro, 2)
        ]);

        var resultado = await despachador.DespacharAsync(
            mensaje, CancellationToken.None);

        Assert.True(resultado.IsSuccess);

        Assert.Equal(140, entorno.Productos[Cuaderno].Stock);
        Assert.Equal(38, entorno.Productos[Libro].Stock);
        Assert.Equal(2, entorno.Movimientos.Count);

        Assert.All(entorno.Movimientos, movimiento =>
        {
            Assert.Equal(mensaje.MessageId, movimiento.MessageId);
            Assert.Equal(2, movimiento.UsuarioId);
            Assert.Equal(TipoMovimientoStock.Venta, movimiento.Tipo);
        });

        var respuesta = VerificarRespuesta(
            outbox, mensaje, RoutingKeysSaga.StockDescontado);

        Assert.False(respuesta.TryGetProperty("motivo", out _));

        Assert.Equal(2, entorno.Productos[Cuaderno].UsuarioModificacionId);
    }

    [Fact]
    public async Task Stock_insuficiente_confirma_el_rechazo_sin_descontar()
    {
        var entorno = CrearEntorno();
        var outbox = new OutboxFalso(entorno);

        var mensaje = CrearMensaje(false,
        [
            new(Cuaderno, 10),
            new(Libro, 41)
        ]);

        var resultado = await CrearDespachador(entorno, outbox)
            .DespacharAsync(mensaje, CancellationToken.None);

        // Procesar correctamente un rechazo es un éxito.
        Assert.True(resultado.IsSuccess);

        Assert.Equal(150, entorno.Productos[Cuaderno].Stock);
        Assert.Equal(40, entorno.Productos[Libro].Stock);
        Assert.Empty(entorno.Movimientos);
        Assert.Equal(0, entorno.IntentosCambio);

        var respuesta = VerificarRespuesta(
            outbox, mensaje, RoutingKeysSaga.StockRechazado);

        Assert.Contains(
            "Stock insuficiente",
            respuesta.GetProperty("motivo").GetString());

        var productos = respuesta
            .GetProperty("productosConProblema");

        Assert.Equal(1, productos.GetArrayLength());
        Assert.Equal(Libro, productos[0].GetString());
    }

    [Fact]
    public async Task Anulacion_solicitada_restaura_y_guarda_respuesta()
    {
        var entorno = CrearEntorno(anulacion: true);
        var outbox = new OutboxFalso(entorno);

        var mensaje = CrearMensaje(true,
        [
            new(Cuaderno, 10),
            new(Libro, 2)
        ]);

        var resultado = await CrearDespachador(entorno, outbox)
            .DespacharAsync(mensaje, CancellationToken.None);

        Assert.True(resultado.IsSuccess);

        Assert.Equal(160, entorno.Productos[Cuaderno].Stock);
        Assert.Equal(42, entorno.Productos[Libro].Stock);
        Assert.Equal(2, entorno.Movimientos.Count);

        Assert.All(entorno.Movimientos, movimiento =>
        {
            Assert.Equal(mensaje.MessageId, movimiento.MessageId);
            Assert.Equal(1, movimiento.UsuarioId);
            Assert.Equal(
                TipoMovimientoStock.Anulacion,
                movimiento.Tipo);
        });

        VerificarRespuesta(
            outbox, mensaje, RoutingKeysSaga.StockRestaurado);

        Assert.Equal(1, entorno.Productos[Cuaderno].UsuarioModificacionId);
    }

    [Fact]
    public async Task Anulacion_fallida_confirma_respuesta_sin_restaurar()
    {
        var entorno = CrearEntorno(anulacion: true);
        var outbox = new OutboxFalso(entorno);

        var mensaje = CrearMensaje(true,
        [
            new(Cuaderno, 10),
            new(Inexistente, 2)
        ]);

        var resultado = await CrearDespachador(entorno, outbox)
            .DespacharAsync(mensaje, CancellationToken.None);

        Assert.True(resultado.IsSuccess);
        Assert.Equal(150, entorno.Productos[Cuaderno].Stock);
        Assert.Empty(entorno.Movimientos);
        Assert.Equal(0, entorno.IntentosCambio);

        var respuesta = VerificarRespuesta(
            outbox,
            mensaje,
            RoutingKeysSaga.StockRestauracionFallida);

        Assert.Contains(
            "No existe",
            respuesta.GetProperty("motivo").GetString());

        var productos = respuesta
            .GetProperty("productosConProblema");

        Assert.Equal(1, productos.GetArrayLength());
        Assert.Equal(Inexistente, productos[0].GetString());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Falla_del_outbox_revierte_stock_y_movimientos(
        bool anulacion)
    {
        var entorno = CrearEntorno(anulacion);

        var outbox = new OutboxFalso(entorno)
        {
            Fallar = true
        };

        var mensaje = CrearMensaje(anulacion,
        [
            new(Cuaderno, 10),
            new(Libro, 2)
        ]);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => CrearDespachador(entorno, outbox)
                .DespacharAsync(mensaje, CancellationToken.None));

        Assert.Equal(150, entorno.Productos[Cuaderno].Stock);
        Assert.Equal(40, entorno.Productos[Libro].Stock);

        Assert.Null(
            entorno.Productos[Cuaderno].UsuarioModificacionId);

        Assert.Empty(entorno.Movimientos);
        Assert.Empty(outbox.Mensajes);
        Assert.Equal(2, entorno.IntentosCambio);
        Assert.False(entorno.EnTransaccion);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Usuario_incorrecto_impide_procesar_el_evento(
        bool anulacion)
    {
        var entorno = CrearEntorno(anulacion);
        entorno.UsuarioId = 99;

        var outbox = new OutboxFalso(entorno);

        var mensaje = CrearMensaje(
            anulacion, [new(Cuaderno, 10)]);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => CrearDespachador(entorno, outbox)
                .DespacharAsync(mensaje, CancellationToken.None));

        Assert.Equal(150, entorno.Productos[Cuaderno].Stock);
        Assert.Empty(entorno.Movimientos);
        Assert.Empty(outbox.Mensajes);
        Assert.Equal(0, entorno.IntentosCambio);
    }

    [Theory]
    [InlineData(false, "ausente")]
    [InlineData(true, "ausente")]
    [InlineData(false, "null")]
    [InlineData(true, "null")]
    [InlineData(false, "[]")]
    [InlineData(true, "[]")]
    [InlineData(false, "{}")]
    [InlineData(true, "{}")]
    [InlineData(false, "[null]")]
    [InlineData(true, "[null]")]
    [InlineData(false, """[{"productoId":"abc","cantidad":1}]""")]
    [InlineData(true, """[{"productoId":"abc","cantidad":1}]""")]
    [InlineData(false, """[{"productoId":"6750d0000000000000000001","cantidad":0}]""")]
    [InlineData(true, """[{"productoId":"6750d0000000000000000001","cantidad":0}]""")]
    [InlineData(false, """[{"productoId":"6750d0000000000000000001","cantidad":"10"}]""")]
    [InlineData(true, """[{"productoId":"6750d0000000000000000001","cantidad":"10"}]""")]
    public async Task Lineas_invalidas_no_modifican_stock_ni_outbox(
        bool anulacion,
        string lineasJson)
    {
        var entorno = CrearEntorno(anulacion);
        var outbox = new OutboxFalso(entorno);

        var original = CrearMensaje(
            anulacion, [new(Cuaderno, 10)]);

        var json = JsonNode.Parse(
            original.ContenidoJson)!.AsObject();

        if (lineasJson == "ausente")
            json.Remove("lineas");
        else
            json["lineas"] = JsonNode.Parse(lineasJson);

        var mensaje = MensajeSaga.Crear(
            original.RoutingKey,
            json.ToJsonString()).Valor;

        await Assert.ThrowsAsync<JsonException>(
            async () => await CrearDespachador(entorno, outbox)
                .DespacharAsync(mensaje, CancellationToken.None));

        Assert.Equal(150, entorno.Productos[Cuaderno].Stock);
        Assert.Equal(40, entorno.Productos[Libro].Stock);

        Assert.Empty(entorno.Movimientos);
        Assert.Empty(outbox.Mensajes);
        Assert.Equal(0, entorno.IntentosCambio);
    }

    private sealed class OutboxFalso(
        EntornoStockFalso entorno) : IOutbox
    {
        public List<MensajeSalida> Mensajes { get; } = [];

        public bool Fallar { get; init; }

        public Task GuardarAsync(
            MensajeSalida mensaje,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (!entorno.EnTransaccion)
            {
                throw new InvalidOperationException(
                    "El Outbox debe participar en la transacción.");
            }

            if (Fallar)
                throw new InvalidOperationException(
                    "Falla simulada del Outbox.");

            Mensajes.Add(mensaje);

            return Task.CompletedTask;
        }
    }
}
