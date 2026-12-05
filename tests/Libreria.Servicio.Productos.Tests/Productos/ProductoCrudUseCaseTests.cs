using Libreria.Servicio.Productos.Domain;
using Libreria.Servicio.Productos.Application.Models.Productos;
using Libreria.Servicio.Productos.Application.UseCases.Productos;
using Libreria.Servicio.Productos.Application.Validators;
using Libreria.Servicio.Productos.Domain.Entities;
using Libreria.Servicio.Productos.Tests.Fakes;

namespace Libreria.Servicio.Productos.Tests.Productos;

public sealed class ProductoCrudUseCaseTests
{
    [Fact]
    public async Task Validar_producto_invalido_devuelve_errores_de_negocio()
    {
        var productos = new ProductoRepositoryFalso();
        var catalogos = new CatalogoProductoRepositoryFalso();

        var validator =
            new ProductoValidator(productos, catalogos);

        var input = new ProductoInput
        {
            Nombre = "",
            EsPerecedero = true,
            FechaVencimiento = null,
            Stock = -1,
            PrecioVenta = -10,
            CostoAdquisicion = -5,
            CategoriaId = string.Empty,
            MarcaId = string.Empty
        };

        var resultado =
            await validator.ValidarAsync(input);

        Assert.False(resultado.EsExito);
        Assert.Equal(TipoError.Validacion, resultado.Tipo);

        Assert.Contains("Nombre", resultado.Errores.Keys);
        Assert.Contains("Stock", resultado.Errores.Keys);
        Assert.Contains("PrecioVenta", resultado.Errores.Keys);
        Assert.Contains("CostoAdquisicion", resultado.Errores.Keys);
        Assert.Contains("FechaVencimiento", resultado.Errores.Keys);
        Assert.Contains("CategoriaId", resultado.Errores.Keys);
        Assert.Contains("MarcaId", resultado.Errores.Keys);
    }

    [Fact]
    public async Task Validar_nombre_duplicado_devuelve_validacion()
    {
        var productos = new ProductoRepositoryFalso();
        var catalogos = CrearCatalogosValidos(
            out var categoria,
            out var marca);

        productos.Agregar(
            CrearProducto(
                "Producto duplicado",
                categoria,
                marca));

        var validator =
            new ProductoValidator(productos, catalogos);

        var input = CrearInput(
            "Producto duplicado",
            categoria.Id,
            marca.Id);

        var resultado =
            await validator.ValidarAsync(input);

        Assert.False(resultado.EsExito);
        Assert.Equal(TipoError.Validacion, resultado.Tipo);
        Assert.Contains("Nombre", resultado.Errores.Keys);
    }

    [Fact]
    public async Task Crear_producto_valido_guarda_referencias_embebidas()
    {
        var productos = new ProductoRepositoryFalso();

        var catalogos = CrearCatalogosValidos(
            out var categoria,
            out var marca);

        var validator =
            new ProductoValidator(productos, catalogos);

        var useCase =
            new CrearProductoUseCase(
                productos,
                catalogos,
                validator, new UsuarioActualFalso());

        var input = CrearInput(
            "Producto nuevo",
            categoria.Id,
            marca.Id);

        var resultado =
            await useCase.EjecutarAsync(input);

        Assert.True(resultado.EsExito);
        Assert.NotEqual(string.Empty, resultado.Valor);

        var creado =
            await productos.ObtenerPorIdAsync(
                resultado.Valor,
                true);

        Assert.NotNull(creado);

        Assert.Equal(
            categoria.Id,
            creado.Categoria.Id);

        Assert.Equal(
            "Arte",
            creado.Categoria.Nombre);

        Assert.Equal(
            marca.Id,
            creado.Marca.Id);

        Assert.Equal(
            "Marca prueba",
            creado.Marca.Nombre);
    }

    [Fact]
    public async Task Actualizar_producto_valido_cambia_datos()
    {
        var productos = new ProductoRepositoryFalso();

        var catalogos = CrearCatalogosValidos(
            out var categoria,
            out var marca);

        var producto =
            CrearProducto(
                "Producto original",
                categoria,
                marca);

        productos.Agregar(producto);

        var validator =
            new ProductoValidator(productos, catalogos);

        var useCase =
            new ActualizarProductoUseCase(
                productos,
                catalogos,
                validator, new UsuarioActualFalso());

        var input = CrearInput(
            "Producto actualizado",
            categoria.Id,
            marca.Id);

        input.Stock = 25;
        input.PrecioVenta = 30m;
        input.CostoAdquisicion = 20m;

        var resultado =
            await useCase.EjecutarAsync(
                producto.Id,
                input);

        Assert.True(resultado.EsExito);

        var actualizado =
            await productos.ObtenerPorIdAsync(
                producto.Id,
                true);

        Assert.NotNull(actualizado);

        Assert.Equal(
            "Producto actualizado",
            actualizado.Nombre);

        Assert.Equal(25, actualizado.Stock);
        Assert.Equal(30m, actualizado.PrecioVenta);
        Assert.Equal(
            20m,
            actualizado.CostoAdquisicionActual);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task Escrituras_sin_usuario_devuelven_error(
        int? usuarioId)
    {
        var productos = new ProductoRepositoryFalso();

        var catalogos = CrearCatalogosValidos(
            out var categoria, out var marca);

        var producto = CrearProducto(
            "Producto original", categoria, marca);

        productos.Agregar(producto);

        var validator = new ProductoValidator(
            productos, catalogos);

        var usuario = new UsuarioActualFalso(usuarioId);

        var crear = new CrearProductoUseCase(
            productos, catalogos, validator, usuario);

        var actualizar = new ActualizarProductoUseCase(
            productos, catalogos, validator, usuario);

        var cambiarEstado = new CambiarEstadoProductoUseCase(
            productos, usuario);

        var input = CrearInput(
            "Producto nuevo", categoria.Id, marca.Id);

        var creacion = await crear.EjecutarAsync(input);
        var edicion = await actualizar.EjecutarAsync(producto.Id, input);
        var baja = await cambiarEstado.EjecutarAsync(producto.Id, false);

        foreach (var resultado in new Result[] { creacion, edicion, baja })
        {
            Assert.True(resultado.IsError);
            Assert.Equal(TipoError.Validacion, resultado.Tipo);
            Assert.Contains("UsuarioId", resultado.Errores.Keys);
        }

        var existentes = await productos.ObtenerActivasAsync();

        Assert.Single(existentes);
        Assert.Equal("Producto original", producto.Nombre);
        Assert.True(producto.Estado);
    }

    [Fact]
    public async Task Normaliza_nombre_antes_de_validar_duplicados()
    {
        var productos = new ProductoRepositoryFalso();

        var catalogos = CrearCatalogosValidos(
            out var categoria, out var marca);

        productos.Agregar(
            CrearProducto("Cuaderno Espiral", categoria, marca));

        var validator = new ProductoValidator(
            productos, catalogos);

        var input = CrearInput(
            "  Cuaderno   Espiral  ", categoria.Id, marca.Id);

        var resultado = await validator.ValidarAsync(input);

        Assert.True(resultado.IsError);
        Assert.Contains("Nombre", resultado.Errores.Keys);
        Assert.Equal("Cuaderno Espiral", input.Nombre);
    }

    private static CatalogoProductoRepositoryFalso
        CrearCatalogosValidos(
            out Categoria categoria,
            out Marca marca)
    {
        var catalogos =
            new CatalogoProductoRepositoryFalso();

        categoria = new Categoria
        {
            Id = MongoDB.Bson.ObjectId.GenerateNewId().ToString(),
            Codigo = "CAT-TEST",
            Nombre = "Arte",
            Ubicacion = "Vitrina",
            Estado = true
        };

        marca = new Marca
        {
            Id = MongoDB.Bson.ObjectId.GenerateNewId().ToString(),
            Nombre = "Marca prueba",
            PaisOrigen = "Bolivia",
            Estado = true
        };

        catalogos.AgregarCategoria(categoria);
        catalogos.AgregarMarca(marca);

        return catalogos;
    }

    private static ProductoInput CrearInput(
        string nombre,
        string categoriaId,
        string marcaId)
    {
        return new ProductoInput
        {
            Nombre = nombre,
            DescripcionEspecifica = "Prueba",
            EsPerecedero = false,
            FechaVencimiento = null,
            Stock = 10,
            PrecioVenta = 15m,
            CostoAdquisicion = 10m,
            CategoriaId = categoriaId,
            MarcaId = marcaId
        };
    }

    private static Producto CrearProducto(
        string nombre,
        Categoria categoria,
        Marca marca)
    {
        return new Producto
        {
            Id = MongoDB.Bson.ObjectId.GenerateNewId().ToString(),
            Nombre = nombre,
            Stock = 10,
            PrecioVenta = 15m,
            CostoAdquisicionActual = 10m,
            Estado = true,

            Categoria = new ReferenciaCatalogo
            {
                Id = categoria.Id,
                Nombre = categoria.Nombre
            },

            Marca = new ReferenciaCatalogo
            {
                Id = marca.Id,
                Nombre = marca.Nombre
            },

            FechaCreacion = DateTime.UtcNow
        };
    }
}