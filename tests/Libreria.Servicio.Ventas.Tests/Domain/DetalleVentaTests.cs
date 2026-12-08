using Libreria.Servicio.Ventas.Domain.Entities;

namespace Libreria.Servicio.Ventas.Tests.Domain;

public sealed class DetalleVentaTests
{
    [Fact]
    public void Crear_con_datos_validos_normaliza_y_calcula()
    {
        var resultado = DetalleVenta.Crear(
            " 6750D0000000000000000001 ", "  Cuaderno\t espiral  ", 3, 15.50m, 10m);

        Assert.True(resultado.IsSuccess);
        Assert.Equal("6750d0000000000000000001", resultado.Valor.ProductoId);
        Assert.Equal("Cuaderno espiral", resultado.Valor.ProductoNombre);
        Assert.Equal(46.50m, resultado.Valor.Importe);
        Assert.Equal(16.50m, resultado.Valor.Ganancia);
    }

    [Fact]
    public void Crear_redondea_valores_a_la_escala_de_sql_server()
    {
        var resultado = DetalleVenta.Crear(
            "6750d0000000000000000001", "Producto", 2, 10.125m, 5.124m);

        Assert.Equal(10.13m, resultado.Valor.PrecioUnitario);
        Assert.Equal(5.12m, resultado.Valor.CostoUnitario);
        Assert.Equal(20.26m, resultado.Valor.Importe);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("123")]
    [InlineData("6750d000000000000000000z")]
    [InlineData("6750d00000000000000000001")]
    public void Crear_rechaza_identificador_de_producto_invalido(string? id)
    {
        var resultado = DetalleVenta.Crear(id, "Producto", 1, 10m, 5m);

        Assert.True(resultado.IsError);
        Assert.Contains(nameof(DetalleVenta.ProductoId), resultado.Errores.Keys);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Crear_rechaza_nombre_vacio(string? nombre)
    {
        var resultado = DetalleVenta.Crear("6750d0000000000000000001", nombre, 1, 10m, 5m);

        Assert.True(resultado.IsError);
        Assert.Contains(nameof(DetalleVenta.ProductoNombre), resultado.Errores.Keys);
    }

    [Fact]
    public void Crear_rechaza_nombre_mayor_a_doscientos_caracteres()
    {
        var resultado = DetalleVenta.Crear(
            "6750d0000000000000000001", new string('a', 201), 1, 10m, 5m);

        Assert.True(resultado.IsError);
        Assert.Contains(nameof(DetalleVenta.ProductoNombre), resultado.Errores.Keys);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(-50)]
    public void Crear_rechaza_cantidad_no_positiva(int cantidad)
    {
        var resultado = DetalleVenta.Crear(
            "6750d0000000000000000001", "Producto", cantidad, 10m, 5m);

        Assert.True(resultado.IsError);
        Assert.Contains(nameof(DetalleVenta.Cantidad), resultado.Errores.Keys);
    }

    [Theory]
    [InlineData(-1, 5)]
    [InlineData(10, -1)]
    [InlineData(10000000000, 5)]
    [InlineData(10, 10000000000)]
    public void Crear_rechaza_precio_o_costo_fuera_del_decimal_sql(
        double precio,
        double costo)
    {
        var resultado = DetalleVenta.Crear(
            "6750d0000000000000000001", "Producto", 1, (decimal)precio, (decimal)costo);

        Assert.True(resultado.IsError);
    }
}
