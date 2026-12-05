using Libreria.Servicio.Productos.Application.Abstractions;
using Libreria.Servicio.Productos.Infrastructure.Mongo;
using Libreria.Servicio.Productos.Infrastructure.Repositories;
using MongoDB.Driver;
using Libreria.Servicio.Productos.Domain.Entities;

namespace Libreria.Servicio.Productos.Tests.Integracion;

public sealed class MongoProductoRepositoryTests
{
    private const string ProductoSemilla =
        "6750d0000000000000000001";

    private const string CategoriaSemilla =
        "6750ca000000000000000001";

    private const string MarcaSemilla =
        "6750b0000000000000000001";

    [MongoFact]
    public async Task Producto_semilla_se_deserializa_con_objectid_y_embebidos()
    {
        MongoSerialization.Configurar();

        var cadena =
            Environment.GetEnvironmentVariable(
                MongoFactAttribute.Variable)!;

        var mongoUrl = new MongoUrl(cadena);

        var cliente = new MongoClient(mongoUrl);

        var database = cliente.GetDatabase(
            mongoUrl.DatabaseName);

        var context = new MongoContext(database);

        var repository = new MongoProductoRepository(
            context,
            new UsuarioFijo());

        var producto =
            await repository.ObtenerPorIdAsync(
                ProductoSemilla,
                true);

        Assert.NotNull(producto);

        Assert.Equal(
            "Cuaderno Espiral 100 hojas",
            producto.Nombre);

        Assert.Equal(ProductoSemilla, producto.Id);
        Assert.Equal(1, producto.UsuarioCreacionId);
        Assert.Null(producto.UsuarioModificacionId);

        Assert.Equal(150, producto.Stock);
        Assert.Equal(15m, producto.PrecioVenta);
        Assert.Equal(10m, producto.CostoAdquisicionActual);

        Assert.Equal(
            CategoriaSemilla,
            producto.Categoria.Id);

        Assert.Equal(
            "Material escolar",
            producto.Categoria.Nombre);

        Assert.Equal(
            MarcaSemilla,
            producto.Marca.Id);

        Assert.Equal(
            "Faber-Castell",
            producto.Marca.Nombre);

        var historico =
            Assert.Single(producto.HistoricoCostos);

        Assert.Equal(
            10m,
            historico.CostoAdquisicion);

        Assert.Equal(
            "Registro inicial",
            historico.Motivo);
    }

    [MongoFact]
    public async Task Consultas_para_venta_respetan_filtros_e_identificadores()
    {
        MongoSerialization.Configurar();

        var cadena = Environment.GetEnvironmentVariable(
            MongoFactAttribute.Variable)!;

        var mongoUrl = new MongoUrl(cadena);
        var cliente = new MongoClient(mongoUrl);
        var database = cliente.GetDatabase(mongoUrl.DatabaseName);
        var context = new MongoContext(database);

        var repository = new MongoProductoRepository(
            context, new UsuarioFijo());

        var prefijo = $"US155-{Guid.NewGuid():N}";

        Producto Crear(string nombre, bool estado, int stock) => new()
        {
            Id = MongoDB.Bson.ObjectId.GenerateNewId().ToString(),
            Nombre = nombre,
            Estado = estado,
            Stock = stock,
            PrecioVenta = 15m,
            CostoAdquisicionActual = 10m,
            UsuarioCreacionId = 1,
            FechaCreacion = DateTime.UtcNow
        };

        var activo = Crear($"{prefijo} Disponible", true, 10);
        var agotado = Crear($"{prefijo} Agotado", true, 0);
        var inactivo = Crear($"{prefijo} Inactivo", false, 20);

        var soloDescripcion = Crear(
            $"Otro-{Guid.NewGuid():N}", true, 10);

        soloDescripcion.DescripcionEspecifica = prefijo;

        var productos = new[]
        {
            activo, agotado, inactivo, soloDescripcion
        };

        var ids = productos.Select(p => p.Id).ToArray();

        var coleccion = database.GetCollection<Producto>("productos");

        try
        {
            await coleccion.InsertManyAsync(productos);

            var encontrados = await repository.BuscarDisponiblesAsync(
                prefijo.ToUpperInvariant());

            Assert.Equal(activo.Id, Assert.Single(encontrados).Id);

            var sinCoincidencias =
                await repository.BuscarDisponiblesAsync(prefijo + ".*");

            Assert.Empty(sinCoincidencias);

            var paraVenta = await repository.ObtenerPorIdsAsync(
                new[]
                {
                    activo.Id,
                    agotado.Id,
                    inactivo.Id,
                    activo.Id,
                    "ffffffffffffffffffffffff"
                });

            Assert.Equal(3, paraVenta.Count);

            Assert.Contains(paraVenta,
                p => p.Id == activo.Id
                    && p.PrecioVenta == 15m
                    && p.CostoAdquisicionActual == 10m);

            Assert.Contains(paraVenta,
                p => p.Id == agotado.Id && p.Stock == 0);

            Assert.Contains(paraVenta,
                p => p.Id == inactivo.Id && !p.Estado);

            Assert.DoesNotContain(paraVenta,
                p => p.Id == soloDescripcion.Id);
        }
        finally
        {
            await coleccion.DeleteManyAsync(
                Builders<Producto>.Filter.In(p => p.Id, ids));
        }
    }

    private sealed class UsuarioFijo : IUsuarioActual
    {
        public int? UsuarioId => 1;

        public string? NombreUsuario => "admin";

        public string? Iniciales => "A.";
    }

    [MongoFact]
    public async Task Cambiar_costo_actualiza_producto_y_agrega_historico()
    {
        MongoSerialization.Configurar();

        var cadena =
            Environment.GetEnvironmentVariable(
                MongoFactAttribute.Variable)!;

        var mongoUrl = new MongoUrl(cadena);
        var cliente = new MongoClient(mongoUrl);

        var database =
            cliente.GetDatabase(mongoUrl.DatabaseName);

        var context = new MongoContext(database);

        var repository =
            new MongoProductoRepository(
                context,
                new UsuarioFijo());

        var producto = new Producto
        {
            Nombre =
                $"Producto integración {Guid.NewGuid():N}",
            DescripcionEspecifica =
                "Prueba automática de histórico",
            Stock = 5,
            PrecioVenta = 20m,
            CostoAdquisicionActual = 11m,
            Estado = true,

            Categoria = new ReferenciaCatalogo
            {
                Id = CategoriaSemilla,
                Nombre = "Material escolar"
            },

            Marca = new ReferenciaCatalogo
            {
                Id = MarcaSemilla,
                Nombre = "Faber-Castell"
            }
        };

        try
        {
            await repository.CrearAsync(producto);

            var creado =
                await repository.ObtenerPorIdAsync(
                    producto.Id,
                    true);

            Assert.NotNull(creado);

            var inicial =
                Assert.Single(creado.HistoricoCostos);

            Assert.Equal(11m, inicial.CostoAdquisicion);
            Assert.Equal("Registro inicial", inicial.Motivo);
            Assert.Equal(1, inicial.UsuarioCreacionId);
            Assert.Equal(1, creado.UsuarioCreacionId);
            Assert.Null(creado.UsuarioModificacionId);

            creado.CostoAdquisicionActual = 13.50m;

            var actualizado =
                await repository.ActualizarAsync(creado);

            Assert.True(actualizado);

            var persistido =
                await repository.ObtenerPorIdAsync(
                    producto.Id,
                    true);

            Assert.NotNull(persistido);
            Assert.Equal(1, persistido.UsuarioCreacionId);
            Assert.Equal(1, persistido.UsuarioModificacionId);
            Assert.NotNull(persistido.FechaModificacion);
            Assert.Equal(
                13.50m,
                persistido.CostoAdquisicionActual);

            Assert.Equal(
                2,
                persistido.HistoricoCostos.Count);

            var nuevo =
                persistido.HistoricoCostos
                    .OrderBy(item => item.FechaVigencia)
                    .Last();

            Assert.Equal(
                13.50m,
                nuevo.CostoAdquisicion);

            Assert.Equal(
                "Edición manual",
                nuevo.Motivo);
        }
        finally
        {
            var coleccion =
                database.GetCollection<Producto>("productos");

            await coleccion.DeleteOneAsync(
                productoMongo =>
                    productoMongo.Id
                        == producto.Id);
        }
    }
}
