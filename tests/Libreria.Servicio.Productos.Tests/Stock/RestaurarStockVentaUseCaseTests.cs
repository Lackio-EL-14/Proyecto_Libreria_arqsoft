using Libreria.Servicio.Productos.Application.Mensajeria.Eventos;
using Libreria.Servicio.Productos.Application.UseCases.Stock;
using Libreria.Servicio.Productos.Domain;
using Libreria.Servicio.Productos.Tests.Fakes;

namespace Libreria.Servicio.Productos.Tests.Stock;

public sealed class RestaurarStockVentaUseCaseTests
{
    private const string Cuaderno = "6750d0000000000000000001";
    private const string Libro = "6750d0000000000000000003";
    private const string Inexistente = "ffffffffffffffffffffffff";

    private static EntornoStockFalso CrearEntorno()
    {
        var entorno = new EntornoStockFalso
        {
            UsuarioId = 1
        };

        entorno.Agregar(Cuaderno, "Cuaderno Espiral", 140);
        entorno.Agregar(Libro, "Libro Matemáticas", 38);

        return entorno;
    }

    private static RestaurarStockVentaUseCase CrearCaso(
        EntornoStockFalso entorno) =>
        new(entorno, entorno, entorno, entorno);

    [Fact]
    public async Task Restaura_todas_las_lineas_y_registra_auditoria()
    {
        var entorno = CrearEntorno();
        var messageId = Guid.NewGuid();

        var resultado = await CrearCaso(entorno).EjecutarAsync(
            4, messageId,
            [
                new(Cuaderno, 10),
                new(Libro, 2)
            ]);

        Assert.True(resultado.IsSuccess);

        Assert.Equal(150, entorno.Productos[Cuaderno].Stock);
        Assert.Equal(40, entorno.Productos[Libro].Stock);
        Assert.Equal(2, entorno.Movimientos.Count);

        Assert.All(entorno.Movimientos, movimiento =>
        {
            Assert.Equal(4, movimiento.VentaId);
            Assert.Equal(1, movimiento.UsuarioId);
            Assert.Equal(messageId, movimiento.MessageId);
            Assert.Equal(TipoMovimientoStock.Anulacion, movimiento.Tipo);

            var producto = entorno.Productos[movimiento.ProductoId];

            Assert.Equal(1, producto.UsuarioModificacionId);
            Assert.Equal(movimiento.Fecha, producto.FechaModificacion);
        });

        Assert.Contains(entorno.Movimientos,
            m => m.ProductoId == Cuaderno && m.Cantidad == 10);

        Assert.Contains(entorno.Movimientos,
            m => m.ProductoId == Libro && m.Cantidad == 2);
    }

    [Fact]
    public async Task Restaura_stock_de_un_producto_inactivo()
    {
        var entorno = CrearEntorno();
        entorno.Productos[Cuaderno].Estado = false;

        var resultado = await CrearCaso(entorno).EjecutarAsync(
            4, Guid.NewGuid(),
            [new(Cuaderno, 10)]);

        Assert.True(resultado.IsSuccess);
        Assert.Equal(150, entorno.Productos[Cuaderno].Stock);
        Assert.False(entorno.Productos[Cuaderno].Estado);
        Assert.Single(entorno.Movimientos);
    }

    [Fact]
    public async Task Restaura_stock_de_un_producto_agotado()
    {
        var entorno = CrearEntorno();
        entorno.Productos[Cuaderno].Stock = 0;

        var resultado = await CrearCaso(entorno).EjecutarAsync(
            4, Guid.NewGuid(),
            [new(Cuaderno, 10)]);

        Assert.True(resultado.IsSuccess);
        Assert.Equal(10, entorno.Productos[Cuaderno].Stock);
        Assert.Single(entorno.Movimientos);
    }

    [Fact]
    public async Task Producto_inexistente_impide_restaurar_todas_las_lineas()
    {
        var entorno = CrearEntorno();

        var resultado = await CrearCaso(entorno).EjecutarAsync(
            4, Guid.NewGuid(),
            [
                new(Cuaderno, 10),
                new(Inexistente, 2)
            ]);

        Assert.True(resultado.IsError);
        Assert.Contains(Inexistente, resultado.ProductosConProblema);
        Assert.Equal(140, entorno.Productos[Cuaderno].Stock);
        Assert.Empty(entorno.Movimientos);
        Assert.Equal(0, entorno.IntentosCambio);
    }

    [Fact]
    public async Task Rechaza_restauracion_que_desborda_el_stock()
    {
        var entorno = CrearEntorno();
        entorno.Productos[Libro].Stock = int.MaxValue - 1;

        var resultado = await CrearCaso(entorno).EjecutarAsync(
            4, Guid.NewGuid(),
            [
                new(Cuaderno, 10),
                new(Libro, 2)
            ]);

        Assert.True(resultado.IsError);
        Assert.Contains(Libro, resultado.ProductosConProblema);
        Assert.Equal(140, entorno.Productos[Cuaderno].Stock);
        Assert.Equal(int.MaxValue - 1, entorno.Productos[Libro].Stock);
        Assert.Empty(entorno.Movimientos);
    }

    [Fact]
    public async Task Agrupa_productos_repetidos_al_restaurar()
    {
        var entorno = CrearEntorno();

        var resultado = await CrearCaso(entorno).EjecutarAsync(
            4, Guid.NewGuid(),
            [
                new(Cuaderno, 4),
                new(Cuaderno, 6)
            ]);

        Assert.True(resultado.IsSuccess);
        Assert.Equal(150, entorno.Productos[Cuaderno].Stock);
        Assert.Equal(10, Assert.Single(entorno.Movimientos).Cantidad);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public async Task Rechaza_cantidades_invalidas(int cantidad)
    {
        var entorno = CrearEntorno();

        var resultado = await CrearCaso(entorno).EjecutarAsync(
            4, Guid.NewGuid(),
            [new(Cuaderno, cantidad)]);

        Assert.True(resultado.IsError);
        Assert.Equal(TipoError.Validacion, resultado.Tipo);
        Assert.Equal(140, entorno.Productos[Cuaderno].Stock);
        Assert.Empty(entorno.Movimientos);
    }

    [Fact]
    public async Task Revierte_todas_las_restauraciones_si_falla_un_movimiento()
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

        Assert.Equal(140, entorno.Productos[Cuaderno].Stock);
        Assert.Equal(38, entorno.Productos[Libro].Stock);
        Assert.Null(entorno.Productos[Cuaderno].UsuarioModificacionId);
        Assert.Empty(entorno.Movimientos);
    }

    [Fact]
    public async Task Descontar_y_restaurar_recupera_el_stock_original()
    {
        var entorno = CrearEntorno();

        entorno.UsuarioId = 2;

        LineaEvento[] lineas =
        [
            new(Cuaderno, 10),
            new(Libro, 2)
        ];

        var venta = await new DescontarStockVentaUseCase(
            entorno, entorno, entorno, entorno)
            .EjecutarAsync(4, Guid.NewGuid(), lineas);

        Assert.True(venta.IsSuccess);
        Assert.Equal(130, entorno.Productos[Cuaderno].Stock);
        Assert.Equal(36, entorno.Productos[Libro].Stock);

        entorno.UsuarioId = 1;

        var anulacion = await CrearCaso(entorno).EjecutarAsync(
            4, Guid.NewGuid(), lineas);

        Assert.True(anulacion.IsSuccess);
        Assert.Equal(140, entorno.Productos[Cuaderno].Stock);
        Assert.Equal(38, entorno.Productos[Libro].Stock);

        Assert.Equal(4, entorno.Movimientos.Count);

        Assert.Equal(2, entorno.Movimientos.Count(
            m => m.Tipo == TipoMovimientoStock.Venta &&
                 m.UsuarioId == 2));

        Assert.Equal(2, entorno.Movimientos.Count(
            m => m.Tipo == TipoMovimientoStock.Anulacion &&
                 m.UsuarioId == 1));

        Assert.Equal(1, entorno.Productos[Cuaderno].UsuarioModificacionId);
    }
}
