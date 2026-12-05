using Libreria.Servicio.Productos.Application.Abstractions;
using Libreria.Servicio.Productos.Application.Mensajeria.Eventos;
using Libreria.Servicio.Productos.Application.Models.Stock;
using Libreria.Servicio.Productos.Application.UseCases.Stock;
using Libreria.Servicio.Productos.Domain;
using Libreria.Servicio.Productos.Domain.Entities;
using Libreria.Servicio.Productos.Infrastructure.Mongo;
using Libreria.Servicio.Productos.Infrastructure.Repositories;
using Libreria.Servicio.Productos.Infrastructure.Transacciones;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Libreria.Servicio.Productos.Tests.Integracion;

public sealed class StockMongoTests : IAsyncLifetime
{
    private const string Cuaderno = "6750d0000000000000000001";
    private const string Libro = "6750d0000000000000000003";
    private const string Inactivo = "6750d0000000000000000005";

    private readonly string _nombreBase =
        $"pruebas_stock_us153_{Guid.NewGuid():N}";

    private MongoClient _cliente = null!;
    private IMongoDatabase _base = null!;
    private MongoContext _context = null!;

    public async Task InitializeAsync()
    {
        var cadena = Environment.GetEnvironmentVariable(
            MongoFactAttribute.Variable);

        if (string.IsNullOrWhiteSpace(cadena))
            return;

        MongoSerialization.Configurar();

        _cliente = new MongoClient(cadena);
        _base = _cliente.GetDatabase(_nombreBase);

        await _base.CreateCollectionAsync("productos");
        await _base.CreateCollectionAsync("movimientosStock");

        _context = new MongoContext(_base);

        await _context.Productos.InsertManyAsync(
        [
            CrearProducto(Cuaderno, "Cuaderno Espiral", 150),
            CrearProducto(Libro, "Libro Matemáticas", 40),
            CrearProducto(Inactivo, "Bolígrafo", 20, false)
        ]);
    }

    public async Task DisposeAsync()
    {
        if (_cliente is not null)
            await _cliente.DropDatabaseAsync(_nombreBase);
    }

    private static Producto CrearProducto(
        string id,
        string nombre,
        int stock,
        bool estado = true) => new()
    {
        Id = id,
        Nombre = nombre,
        Stock = stock,
        Estado = estado,
        PrecioVenta = 15m,
        CostoAdquisicionActual = 10m,
        UsuarioCreacionId = 1,
        FechaCreacion = DateTime.UtcNow
    };

    private Task<Producto> ProductoAsync(string id) =>
        _context.Productos
            .Find(p => p.Id == id)
            .FirstAsync();

    private Task<long> ContarMovimientosAsync() =>
        _context.MovimientosStock.CountDocumentsAsync(
            FilterDefinition<MovimientoStock>.Empty);

    private DescontarStockVentaUseCase CrearDescuento(
        SesionMongo sesion,
        IUnidadDeTrabajo unidad,
        IMovimientoStockRepository? movimientos = null) =>
        new(
            new MongoStockRepository(_context, sesion),
            movimientos ?? new MongoMovimientoStockRepository(
                _context, sesion),
            unidad,
            new UsuarioFijo(2));

    private async Task<ResultadoStock> DescontarAsync(
        int ventaId,
        Guid messageId,
        IReadOnlyList<LineaEvento> lineas,
        CancellationToken ct = default)
    {
        await using var sesion = new SesionMongo(_cliente);

        var unidad = new UnidadDeTrabajoMongo(sesion);

        return await CrearDescuento(sesion, unidad)
            .EjecutarAsync(ventaId, messageId, lineas, ct);
    }

    [MongoFact]
    public async Task Descuento_confirma_stock_movimientos_y_auditoria()
    {
        var messageId = Guid.NewGuid();

        var resultado = await DescontarAsync(
            4, messageId,
            [
                new(Cuaderno, 10),
                new(Libro, 2)
            ]);

        Assert.True(resultado.IsSuccess);

        var cuaderno = await ProductoAsync(Cuaderno);
        var libro = await ProductoAsync(Libro);

        Assert.Equal(140, cuaderno.Stock);
        Assert.Equal(38, libro.Stock);

        Assert.Equal(2, cuaderno.UsuarioModificacionId);
        Assert.Equal(2, libro.UsuarioModificacionId);

        Assert.Equal(1, cuaderno.UsuarioCreacionId);
        Assert.Equal(15m, cuaderno.PrecioVenta);
        Assert.Equal(10m, cuaderno.CostoAdquisicionActual);

        var movimientos = await _context.MovimientosStock
            .Find(FilterDefinition<MovimientoStock>.Empty)
            .ToListAsync();

        Assert.Equal(2, movimientos.Count);

        Assert.All(movimientos, movimiento =>
        {
            Assert.Equal(4, movimiento.VentaId);
            Assert.Equal(2, movimiento.UsuarioId);
            Assert.Equal(messageId, movimiento.MessageId);
            Assert.Equal(TipoMovimientoStock.Venta, movimiento.Tipo);
            Assert.True(ObjectId.TryParse(movimiento.Id, out _));
        });

        var movimientoCuaderno = Assert.Single(
            movimientos.Where(m => m.ProductoId == Cuaderno));

        Assert.Equal(10, movimientoCuaderno.Cantidad);

        Assert.Equal(
            movimientoCuaderno.Fecha,
            cuaderno.FechaModificacion);

        // Verificación del formato BSON real.
        var documentos = await _base
            .GetCollection<BsonDocument>("movimientosStock")
            .Find(FilterDefinition<BsonDocument>.Empty)
            .ToListAsync();

        Assert.All(documentos, documento =>
        {
            Assert.Equal(BsonType.ObjectId, documento["_id"].BsonType);
            Assert.Equal(BsonType.String, documento["productoId"].BsonType);
            Assert.Equal(BsonType.Int32, documento["ventaId"].BsonType);
            Assert.Equal(BsonType.Int32, documento["usuarioId"].BsonType);
            Assert.Equal(BsonType.Int32, documento["cantidad"].BsonType);
            Assert.Equal(BsonType.DateTime, documento["fecha"].BsonType);
            Assert.Equal("Venta", documento["tipo"].AsString);

            Assert.Equal(
                messageId.ToString("D"),
                documento["messageId"].AsString);
        });
    }

    [MongoFact]
    public async Task Rechazo_por_stock_insuficiente_no_modifica_documentos()
    {
        var resultado = await DescontarAsync(
            4, Guid.NewGuid(),
            [
                new(Cuaderno, 10),
                new(Libro, 41)
            ]);

        Assert.True(resultado.IsError);
        Assert.Contains(Libro, resultado.ProductosConProblema);

        Assert.Equal(150, (await ProductoAsync(Cuaderno)).Stock);
        Assert.Equal(40, (await ProductoAsync(Libro)).Stock);

        Assert.Null(
            (await ProductoAsync(Cuaderno)).UsuarioModificacionId);

        Assert.Equal(0L, await ContarMovimientosAsync());
    }

    [MongoFact]
    public async Task Restaura_stock_incluso_si_el_producto_esta_inactivo()
    {
        var venta = await DescontarAsync(
            4, Guid.NewGuid(),
            [
                new(Cuaderno, 10),
                new(Libro, 2)
            ]);

        Assert.True(venta.IsSuccess);

        // Simular una baja posterior a la venta.
        await _context.Productos.UpdateOneAsync(
            p => p.Id == Cuaderno,
            Builders<Producto>.Update.Set(p => p.Estado, false));

        await using var sesion = new SesionMongo(_cliente);

        var restaurar = new RestaurarStockVentaUseCase(
            new MongoStockRepository(_context, sesion),
            new MongoMovimientoStockRepository(_context, sesion),
            new UnidadDeTrabajoMongo(sesion),
            new UsuarioFijo(1));

        var messageId = Guid.NewGuid();

        var resultado = await restaurar.EjecutarAsync(
            4, messageId,
            [
                new(Cuaderno, 10),
                new(Libro, 2)
            ]);

        Assert.True(resultado.IsSuccess);

        var cuaderno = await ProductoAsync(Cuaderno);
        var libro = await ProductoAsync(Libro);

        Assert.Equal(150, cuaderno.Stock);
        Assert.Equal(40, libro.Stock);
        Assert.False(cuaderno.Estado);

        Assert.Equal(1, cuaderno.UsuarioModificacionId);
        Assert.Equal(1, libro.UsuarioModificacionId);

        Assert.Equal(4L, await ContarMovimientosAsync());

        var anulaciones = await _context.MovimientosStock
            .Find(m => m.MessageId == messageId)
            .ToListAsync();

        Assert.Equal(2, anulaciones.Count);

        Assert.All(anulaciones, movimiento =>
        {
            Assert.Equal(
                TipoMovimientoStock.Anulacion,
                movimiento.Tipo);

            Assert.Equal(1, movimiento.UsuarioId);
            Assert.Equal(4, movimiento.VentaId);
        });
    }

    [MongoFact]
    public async Task Rollback_real_si_falla_el_segundo_movimiento()
    {
        await using var sesion = new SesionMongo(_cliente);

        var unidad = new UnidadDeTrabajoMongo(sesion);

        var movimientos = new RepositorioConFalla(
            new MongoMovimientoStockRepository(_context, sesion));

        var caso = CrearDescuento(
            sesion, unidad, movimientos);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => caso.EjecutarAsync(
                4, Guid.NewGuid(),
                [
                    new(Cuaderno, 10),
                    new(Libro, 2)
                ]));

        Assert.Equal(2, movimientos.Intentos);

        Assert.Equal(150, (await ProductoAsync(Cuaderno)).Stock);
        Assert.Equal(40, (await ProductoAsync(Libro)).Stock);

        Assert.Null(
            (await ProductoAsync(Cuaderno)).UsuarioModificacionId);

        Assert.Null(
            (await ProductoAsync(Libro)).FechaModificacion);

        Assert.Equal(0L, await ContarMovimientosAsync());
        Assert.False(sesion.EnTransaccion);
    }

    [MongoFact]
    public async Task Rollback_exterior_revierte_descuento_exitoso()
    {
        await using var sesion = new SesionMongo(_cliente);

        var unidad = new UnidadDeTrabajoMongo(sesion);

        var resultado = await unidad.EjecutarAsync(async ct =>
        {
            var descuento = await CrearDescuento(sesion, unidad)
                .EjecutarAsync(
                    4, Guid.NewGuid(),
                    [new(Cuaderno, 10)], ct);

            Assert.True(descuento.IsSuccess);
            Assert.True(sesion.EnTransaccion);

            // Simula una falla posterior en la operación exterior.
            return Result.Error("Falla exterior.");
        });

        Assert.True(resultado.IsError);
        Assert.Equal(150, (await ProductoAsync(Cuaderno)).Stock);
        Assert.Equal(0L, await ContarMovimientosAsync());
    }

    [MongoFact]
    public async Task Rechazo_de_negocio_permite_commit_exterior_sin_descuento()
    {
        await using var sesion = new SesionMongo(_cliente);

        var unidad = new UnidadDeTrabajoMongo(sesion);

        var resultado = await unidad.EjecutarAsync(async ct =>
        {
            var descuento = await CrearDescuento(sesion, unidad)
                .EjecutarAsync(
                    4, Guid.NewGuid(),
                    [
                        new(Cuaderno, 10),
                        new(Libro, 100)
                    ], ct);

            Assert.True(descuento.IsError);

            // En US-154 se podrá guardar el evento de rechazo.
            return Result.Success();
        });

        Assert.True(resultado.IsSuccess);
        Assert.Equal(150, (await ProductoAsync(Cuaderno)).Stock);
        Assert.Equal(40, (await ProductoAsync(Libro)).Stock);
        Assert.Equal(0L, await ContarMovimientosAsync());
    }

    [MongoFact]
    public async Task Restauracion_no_permite_desbordamiento_de_stock()
    {
        await _context.Productos.UpdateOneAsync(
            p => p.Id == Libro,
            Builders<Producto>.Update.Set(
                p => p.Stock, int.MaxValue - 1));

        await using var sesion = new SesionMongo(_cliente);

        var restaurar = new RestaurarStockVentaUseCase(
            new MongoStockRepository(_context, sesion),
            new MongoMovimientoStockRepository(_context, sesion),
            new UnidadDeTrabajoMongo(sesion),
            new UsuarioFijo(1));

        var resultado = await restaurar.EjecutarAsync(
            4, Guid.NewGuid(),
            [
                new(Cuaderno, 10),
                new(Libro, 2)
            ]);

        Assert.True(resultado.IsError);
        Assert.Contains(Libro, resultado.ProductosConProblema);

        Assert.Equal(150, (await ProductoAsync(Cuaderno)).Stock);
        Assert.Equal(
            int.MaxValue - 1,
            (await ProductoAsync(Libro)).Stock);

        Assert.Equal(0L, await ContarMovimientosAsync());
    }

    [MongoFact]
    public async Task Dos_ventas_concurrentes_no_generan_stock_negativo()
    {
        using var limite = new CancellationTokenSource(
            TimeSpan.FromSeconds(30));

        var barrera = new TaskCompletionSource<bool>(
            TaskCreationOptions.RunContinuationsAsynchronously);

        var lecturas = 0;

        LineaEvento[] lineas = [new(Cuaderno, 100)];

        async Task<ResultadoStock> IntentarVentaAsync(int ventaId)
        {
            var messageId = Guid.NewGuid();

            try
            {
                await using var sesion = new SesionMongo(_cliente);

                var unidad = new UnidadDeTrabajoMongo(sesion);

                return await unidad.EjecutarAsync(async ct =>
                {
                    var repositorio = new MongoStockRepository(
                        _context, sesion);

                    // Ambas transacciones observan el mismo stock.
                    var productos = await repositorio.ObtenerPorIdsAsync(
                        [Cuaderno], ct);

                    Assert.Equal(
                        150,
                        Assert.Single(productos).Stock);

                    if (Interlocked.Increment(ref lecturas) == 2)
                        barrera.TrySetResult(true);

                    await barrera.Task.WaitAsync(ct);

                    return await CrearDescuento(sesion, unidad)
                        .EjecutarAsync(
                            ventaId, messageId, lineas, ct);
                }, limite.Token);
            }
            catch (MongoException excepcion)
                when (excepcion.HasErrorLabel(
                    "TransientTransactionError"))
            {
                // Nueva transacción después del conflicto concurrente.
                // En producción el consumidor realiza el reintento.
                return await DescontarAsync(
                    ventaId,
                    messageId,
                    lineas,
                    limite.Token);
            }
        }

        var resultados = await Task.WhenAll(
            IntentarVentaAsync(4),
            IntentarVentaAsync(5));

        Assert.Single(resultados.Where(r => r.IsSuccess));

        var rechazo = Assert.Single(
            resultados.Where(r => r.IsError));

        Assert.Contains(Cuaderno, rechazo.ProductosConProblema);

        Assert.Equal(50, (await ProductoAsync(Cuaderno)).Stock);

        Assert.Equal(1L, await ContarMovimientosAsync());

        var movimiento = await _context.MovimientosStock
            .Find(FilterDefinition<MovimientoStock>.Empty)
            .FirstAsync();

        Assert.Equal(100, movimiento.Cantidad);
    }

    private sealed class UsuarioFijo(int id) : IUsuarioActual
    {
        public int? UsuarioId => id;
        public string? NombreUsuario => id == 1 ? "admin" : "vendedor";
        public string? Iniciales => id == 1 ? "A" : "V";
    }

    private sealed class RepositorioConFalla(
        IMovimientoStockRepository real) : IMovimientoStockRepository
    {
        public int Intentos { get; private set; }

        public async Task RegistrarAsync(
            MovimientoStock movimiento,
            CancellationToken cancellationToken = default)
        {
            await real.RegistrarAsync(
                movimiento, cancellationToken);

            Intentos++;

            if (Intentos == 2)
                throw new InvalidOperationException(
                    "Falla simulada después del segundo movimiento.");
        }
    }
}
