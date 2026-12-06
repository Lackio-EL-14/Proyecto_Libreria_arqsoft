using Libreria.Servicio.Productos.Application.UseCases.Productos;
using Libreria.Servicio.Productos.Domain;
using Libreria.Servicio.Productos.Domain.Entities;
using Libreria.Servicio.Productos.Tests.Fakes;

namespace Libreria.Servicio.Productos.Tests.Productos;

public sealed class ProductosParaVentaUseCaseTests
{
    private const string Id1 = "6750d0000000000000000001";
    private const string Id2 = "6750d0000000000000000002";
    private const string Id3 = "6750d0000000000000000003";
    private const string Id4 = "6750d0000000000000000004";
    private const string Id5 = "6750d0000000000000000005";
    private const string Inexistente = "ffffffffffffffffffffffff";

    private static ProductoRepositoryFalso CrearRepositorio()
    {
        var repositorio = new ProductoRepositoryFalso();

        repositorio.Agregar(new Producto
        {
            Id = Id1,
            Nombre = "Cuaderno Espiral",
            DescripcionEspecifica = "100 hojas",
            Estado = true,
            Stock = 150,
            PrecioVenta = 15m,
            CostoAdquisicionActual = 10m
        });

        repositorio.Agregar(new Producto
        {
            Id = Id2,
            Nombre = "Cuaderno Escolar",
            Estado = true,
            Stock = 20
        });

        repositorio.Agregar(new Producto
        {
            Id = Id3,
            Nombre = "Cuaderno Agotado",
            Estado = true,
            Stock = 0
        });

        repositorio.Agregar(new Producto
        {
            Id = Id4,
            Nombre = "Cuaderno Inactivo",
            Estado = false,
            Stock = 30
        });

        repositorio.Agregar(new Producto
        {
            Id = Id5,
            Nombre = "Bolígrafo",
            DescripcionEspecifica = "Cuaderno",
            Estado = true,
            Stock = 40
        });

        return repositorio;
    }

    [Theory]
    [InlineData("cuaderno")]
    [InlineData("CUADERNO")]
    [InlineData("  cuaderno  ")]
    public async Task Buscar_solo_devuelve_activos_con_stock_por_nombre(
        string termino)
    {
        var caso = new BuscarProductosUseCase(CrearRepositorio());

        var resultado = await caso.EjecutarAsync(termino);

        Assert.Equal(2, resultado.Count);

        Assert.Contains(resultado, p => p.Id == Id1);
        Assert.Contains(resultado, p => p.Id == Id2);

        Assert.DoesNotContain(resultado, p => p.Id == Id3);
        Assert.DoesNotContain(resultado, p => p.Id == Id4);
        Assert.DoesNotContain(resultado, p => p.Id == Id5);
    }

    [Fact]
    public async Task Buscar_normaliza_espacios_internos_y_mapea_dto()
    {
        var caso = new BuscarProductosUseCase(CrearRepositorio());

        var resultado = await caso.EjecutarAsync(
            "  cuaderno   espiral  ");

        var producto = Assert.Single(resultado);

        Assert.Equal(Id1, producto.Id);
        Assert.Equal("Cuaderno Espiral", producto.Nombre);
        Assert.Equal("100 hojas", producto.DescripcionEspecifica);
        Assert.Equal(15m, producto.PrecioVenta);
        Assert.Equal(150, producto.Stock);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Buscar_sin_termino_devuelve_disponibles(
        string? termino)
    {
        var caso = new BuscarProductosUseCase(CrearRepositorio());

        var resultado = await caso.EjecutarAsync(termino);

        Assert.Equal(3, resultado.Count);
    }

    [Fact]
    public async Task Buscar_sin_coincidencias_devuelve_lista_vacia()
    {
        var caso = new BuscarProductosUseCase(CrearRepositorio());

        Assert.Empty(await caso.EjecutarAsync("inexistente"));
    }

    [Fact]
    public async Task Para_venta_devuelve_datos_vigentes()
    {
        var caso = new ObtenerProductosParaVentaUseCase(
            CrearRepositorio());

        var resultado = await caso.EjecutarAsync(Id1);

        Assert.True(resultado.IsSuccess);

        var producto = Assert.Single(resultado.Valor);

        Assert.Equal(Id1, producto.Id);
        Assert.Equal("Cuaderno Espiral", producto.Nombre);
        Assert.Equal(15m, producto.PrecioVenta);
        Assert.Equal(10m, producto.CostoAdquisicion);
        Assert.Equal(150, producto.Stock);
        Assert.True(producto.Estado);
    }

    [Fact]
    public async Task Para_venta_incluye_agotados_e_inactivos()
    {
        var caso = new ObtenerProductosParaVentaUseCase(
            CrearRepositorio());

        var resultado = await caso.EjecutarAsync($"{Id3},{Id4}");

        Assert.True(resultado.IsSuccess);
        Assert.Equal(2, resultado.Valor.Count);

        Assert.Contains(resultado.Valor,
            p => p.Id == Id3 && p.Stock == 0);

        Assert.Contains(resultado.Valor,
            p => p.Id == Id4 && !p.Estado);
    }

    [Fact]
    public async Task Para_venta_omite_inexistentes_y_repetidos()
    {
        var caso = new ObtenerProductosParaVentaUseCase(
            CrearRepositorio());

        var resultado = await caso.EjecutarAsync(
            $"{Id1}, {Id1}, {Id2}, {Inexistente}");

        Assert.True(resultado.IsSuccess);
        Assert.Equal(2, resultado.Valor.Count);
        Assert.Contains(resultado.Valor, p => p.Id == Id1);
        Assert.Contains(resultado.Valor, p => p.Id == Id2);
    }

    [Fact]
    public async Task Para_venta_sin_coincidencias_devuelve_lista_vacia()
    {
        var caso = new ObtenerProductosParaVentaUseCase(
            CrearRepositorio());

        var resultado = await caso.EjecutarAsync(Inexistente);

        Assert.True(resultado.IsSuccess);
        Assert.Empty(resultado.Valor);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("123")]
    [InlineData("6750D0000000000000000001")]
    [InlineData("6750d0000000000000000001,123")]
    [InlineData("6750d0000000000000000001,")]
    [InlineData(",")]
    public async Task Para_venta_rechaza_identificadores_invalidos(
        string? ids)
    {
        var caso = new ObtenerProductosParaVentaUseCase(
            CrearRepositorio());

        var resultado = await caso.EjecutarAsync(ids);

        Assert.True(resultado.IsError);
        Assert.Equal(TipoError.Validacion, resultado.Tipo);
        Assert.Contains("ids", resultado.Errores.Keys);
    }
}
