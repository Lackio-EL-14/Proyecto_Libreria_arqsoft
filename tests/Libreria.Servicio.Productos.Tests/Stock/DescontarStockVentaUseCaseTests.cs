using Libreria.Servicio.Productos.Application.Mensajeria.Eventos;
using Libreria.Servicio.Productos.Application.UseCases.Stock;
using Libreria.Servicio.Productos.Domain;
using Libreria.Servicio.Productos.Tests.Fakes;

namespace Libreria.Servicio.Productos.Tests.Stock;

public sealed class DescontarStockVentaUseCaseTests
{
    private const string Cuaderno = "6750d0000000000000000001";
    private const string Libro = "6750d0000000000000000003";
    private const string Inactivo = "6750d0000000000000000005";
    private const string Inexistente = "ffffffffffffffffffffffff";

    private static EntornoStockFalso CrearEntorno()
    {
        var entorno = new EntornoStockFalso();

        entorno.Agregar(Cuaderno, "Cuaderno Espiral", 150);
        entorno.Agregar(Libro, "Libro Matemáticas", 40);
        entorno.Agregar(Inactivo, "Bolígrafo", 20, false);

        return entorno;
    }

    private static DescontarStockVentaUseCase CrearCaso(
        EntornoStockFalso entorno) =>
        new(entorno, entorno, entorno, entorno);

    [Fact]
    public async Task Descuenta_todas_las_lineas_y_registra_auditoria()
    {
        var entorno = CrearEntorno();
        var caso = CrearCaso(entorno);
        var messageId = Guid.NewGuid();

        var resultado = await caso.EjecutarAsync(
            4, messageId,
            [
                new(Cuaderno, 10),
                new(Libro, 2)
            ]);

        Assert.True(resultado.IsSuccess);
        Assert.Empty(resultado.ProductosConProblema);

        Assert.Equal(140, entorno.Productos[Cuaderno].Stock);
        Assert.Equal(38, entorno.Productos[Libro].Stock);

        Assert.Equal(2, entorno.Movimientos.Count);

        Assert.All(entorno.Movimientos, movimiento =>
        {
            Assert.Equal(4, movimiento.VentaId);
            Assert.Equal(2, movimiento.UsuarioId);
            Assert.Equal(messageId, movimiento.MessageId);
            Assert.Equal(TipoMovimientoStock.Venta, movimiento.Tipo);

            var producto = entorno.Productos[movimiento.ProductoId];

            Assert.Equal(2, producto.UsuarioModificacionId);
            Assert.Equal(movimiento.Fecha, producto.FechaModificacion);
            Assert.Equal(1, producto.UsuarioCreacionId);
        });

        Assert.Contains(entorno.Movimientos,
            m => m.ProductoId == Cuaderno && m.Cantidad == 10);

        Assert.Contains(entorno.Movimientos,
            m => m.ProductoId == Libro && m.Cantidad == 2);
    }

    [Fact]
    public async Task Stock_insuficiente_no_modifica_ningun_producto()
    {
        var entorno = CrearEntorno();

        var resultado = await CrearCaso(entorno).EjecutarAsync(
            4, Guid.NewGuid(),
            [
                new(Cuaderno, 10),
                new(Libro, 41)
            ]);

        Assert.True(resultado.IsError);
        Assert.Contains(Libro, resultado.ProductosConProblema);
        Assert.Contains("Stock insuficiente", resultado.Motivo);

        Assert.Equal(150, entorno.Productos[Cuaderno].Stock);
        Assert.Equal(40, entorno.Productos[Libro].Stock);
        Assert.Null(entorno.Productos[Cuaderno].UsuarioModificacionId);
        Assert.Empty(entorno.Movimientos);
        Assert.Equal(0, entorno.IntentosCambio);
    }

    [Fact]
    public async Task Identifica_todos_los_productos_con_problemas()
    {
        var entorno = CrearEntorno();

        var resultado = await CrearCaso(entorno).EjecutarAsync(
            4, Guid.NewGuid(),
            [
                new(Cuaderno, 151),
                new(Inactivo, 1),
                new(Inexistente, 1)
            ]);

        Assert.True(resultado.IsError);
        Assert.Equal(3, resultado.ProductosConProblema.Count);

        Assert.Contains(Cuaderno, resultado.ProductosConProblema);
        Assert.Contains(Inactivo, resultado.ProductosConProblema);
        Assert.Contains(Inexistente, resultado.ProductosConProblema);

        Assert.Contains("Cuaderno Espiral", resultado.Motivo);
        Assert.Contains("Bolígrafo", resultado.Motivo);

        Assert.Empty(entorno.Movimientos);
        Assert.Equal(0, entorno.IntentosCambio);
    }

    [Fact]
    public async Task Permite_descontar_exactamente_el_stock_disponible()
    {
        var entorno = CrearEntorno();

        var resultado = await CrearCaso(entorno).EjecutarAsync(
            4, Guid.NewGuid(),
            [new(Libro, 40)]);

        Assert.True(resultado.IsSuccess);
        Assert.Equal(0, entorno.Productos[Libro].Stock);
        Assert.Single(entorno.Movimientos);
    }

    [Fact]
    public async Task Agrupa_las_lineas_repetidas_del_mismo_producto()
    {
        var entorno = CrearEntorno();

        var resultado = await CrearCaso(entorno).EjecutarAsync(
            4, Guid.NewGuid(),
            [
                new(Cuaderno, 10),
                new(Cuaderno, 15)
            ]);

        Assert.True(resultado.IsSuccess);
        Assert.Equal(125, entorno.Productos[Cuaderno].Stock);

        var movimiento = Assert.Single(entorno.Movimientos);

        Assert.Equal(25, movimiento.Cantidad);
        Assert.Equal(Cuaderno, movimiento.ProductoId);
    }

    [Fact]
    public async Task Rechaza_lineas_repetidas_si_la_suma_supera_el_stock()
    {
        var entorno = CrearEntorno();

        var resultado = await CrearCaso(entorno).EjecutarAsync(
            4, Guid.NewGuid(),
            [
                new(Cuaderno, 100),
                new(Cuaderno, 60)
            ]);

        Assert.True(resultado.IsError);
        Assert.Equal(150, entorno.Productos[Cuaderno].Stock);
        Assert.Empty(entorno.Movimientos);
        Assert.Equal(0, entorno.IntentosCambio);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task Rechaza_cantidades_invalidas(int cantidad)
    {
        var entorno = CrearEntorno();

        var resultado = await CrearCaso(entorno).EjecutarAsync(
            4, Guid.NewGuid(),
            [new(Cuaderno, cantidad)]);

        Assert.True(resultado.IsError);
        Assert.Equal(TipoError.Validacion, resultado.Tipo);
        Assert.Equal(150, entorno.Productos[Cuaderno].Stock);
        Assert.Empty(entorno.Movimientos);
    }

    [Theory]
    [InlineData("123")]
    [InlineData("")]
    [InlineData("6750D0000000000000000001")]
    public async Task Rechaza_identificadores_invalidos(string id)
    {
        var entorno = CrearEntorno();

        var resultado = await CrearCaso(entorno).EjecutarAsync(
            4, Guid.NewGuid(),
            [new(id, 1)]);

        Assert.True(resultado.IsError);
        Assert.Equal(TipoError.Validacion, resultado.Tipo);
        Assert.Empty(entorno.Movimientos);
        Assert.Equal(0, entorno.IntentosCambio);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task Exige_usuario_valido(int? usuarioId)
    {
        var entorno = CrearEntorno();
        entorno.UsuarioId = usuarioId;

        var resultado = await CrearCaso(entorno).EjecutarAsync(
            4, Guid.NewGuid(),
            [new(Cuaderno, 1)]);

        Assert.True(resultado.IsError);
        Assert.Contains("usuarioId", resultado.Errores.Keys);
        Assert.Empty(entorno.Movimientos);
        Assert.Equal(0, entorno.IntentosCambio);
    }

    [Fact]
    public async Task Rechaza_venta_sin_lineas()
    {
        var entorno = CrearEntorno();

        var resultado = await CrearCaso(entorno).EjecutarAsync(
            4, Guid.NewGuid(), []);

        Assert.True(resultado.IsError);
        Assert.Contains("lineas", resultado.Errores.Keys);
        Assert.Empty(entorno.Movimientos);
    }

    [Fact]
    public async Task Rechaza_identificadores_de_venta_y_mensaje_invalidos()
    {
        var entorno = CrearEntorno();

        var resultado = await CrearCaso(entorno).EjecutarAsync(
            0, Guid.Empty,
            [new(Cuaderno, 1)]);

        Assert.True(resultado.IsError);
        Assert.Contains("ventaId", resultado.Errores.Keys);
        Assert.Contains("messageId", resultado.Errores.Keys);
        Assert.Equal(0, entorno.IntentosCambio);
    }

    [Fact]
    public async Task Rechaza_desbordamiento_de_cantidades_agrupadas()
    {
        var entorno = CrearEntorno();

        var resultado = await CrearCaso(entorno).EjecutarAsync(
            4, Guid.NewGuid(),
            [
                new(Cuaderno, int.MaxValue),
                new(Cuaderno, 1)
            ]);

        Assert.True(resultado.IsError);
        Assert.Equal(TipoError.Validacion, resultado.Tipo);
        Assert.Equal(0, entorno.IntentosCambio);
    }

    [Fact]
    public async Task Revierte_todo_si_falla_el_segundo_movimiento()
    {
        var entorno = CrearEntorno();
        entorno.FallarEnMovimiento = 2;

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => CrearCaso(entorno).EjecutarAsync(
                4, Guid.NewGuid(),
                [
                    new(Cuaderno, 10),
                    new(Libro, 2)
                ]));

        Assert.Equal(150, entorno.Productos[Cuaderno].Stock);
        Assert.Equal(40, entorno.Productos[Libro].Stock);
        Assert.Null(entorno.Productos[Cuaderno].UsuarioModificacionId);
        Assert.Null(entorno.Productos[Libro].FechaModificacion);
        Assert.Empty(entorno.Movimientos);
        Assert.False(entorno.EnTransaccion);
    }

    [Fact]
    public async Task Revierte_todo_si_falla_la_segunda_actualizacion()
    {
        var entorno = CrearEntorno();
        entorno.FallarEnCambio = 2;

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => CrearCaso(entorno).EjecutarAsync(
                4, Guid.NewGuid(),
                [
                    new(Cuaderno, 10),
                    new(Libro, 2)
                ]));

        Assert.Equal(150, entorno.Productos[Cuaderno].Stock);
        Assert.Equal(40, entorno.Productos[Libro].Stock);
        Assert.Empty(entorno.Movimientos);
        Assert.False(entorno.EnTransaccion);
    }

    [Fact]
    public async Task Participa_en_la_transaccion_exterior()
    {
        var entorno = CrearEntorno();

        var resultado = await entorno.EjecutarAsync(async ct =>
        {
            var descuento = await CrearCaso(entorno).EjecutarAsync(
                4, Guid.NewGuid(),
                [new(Cuaderno, 10)], ct);

            Assert.True(descuento.IsSuccess);
            Assert.Equal(140, entorno.Productos[Cuaderno].Stock);
            Assert.True(entorno.EnTransaccion);

            return Result.Error("Falla de la operación exterior.");
        });

        Assert.True(resultado.IsError);
        Assert.Equal(150, entorno.Productos[Cuaderno].Stock);
        Assert.Empty(entorno.Movimientos);
    }

    [Fact]
    public async Task Rechazo_de_negocio_permite_confirmar_transaccion_exterior()
    {
        var entorno = CrearEntorno();

        var resultado = await entorno.EjecutarAsync(async ct =>
        {
            var descuento = await CrearCaso(entorno).EjecutarAsync(
                4, Guid.NewGuid(),
                [
                    new(Cuaderno, 10),
                    new(Libro, 100)
                ], ct);

            Assert.True(descuento.IsError);

            // US-154 podrá guardar stock.rechazado
            // antes de confirmar la transacción exterior.
            return Result.Success();
        });

        Assert.True(resultado.IsSuccess);
        Assert.Equal(150, entorno.Productos[Cuaderno].Stock);
        Assert.Equal(40, entorno.Productos[Libro].Stock);
        Assert.Empty(entorno.Movimientos);
        Assert.Equal(0, entorno.IntentosCambio);
    }
}
