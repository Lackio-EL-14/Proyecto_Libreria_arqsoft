using Libreria.Servicio.Ventas.Domain;
using Libreria.Servicio.Ventas.Domain.Entities;

namespace Libreria.Servicio.Ventas.Tests.Domain;

public sealed class VentaCreacionTests
{
    [Fact]
    public void Crear_calcula_total_normaliza_copias_y_registra_historial()
    {
        var fecha = new DateTime(2026, 12, 3, 14, 30, 0, DateTimeKind.Utc);
        var resultado = Venta.Crear(Guid.NewGuid(), 3, "  123  45 ",
            "  Librería\t Central  ", [Detalle("01", 2, 15m), Detalle("02", 1, 25m)],
            "  cv ", 7, fecha);

        Assert.True(resultado.IsSuccess);
        var venta = resultado.Valor;
        Assert.Equal("123 45", venta.ClienteCiNit);
        Assert.Equal("Librería Central", venta.ClienteRazonSocial);
        Assert.Equal("CV", venta.VendedorIniciales);
        Assert.Equal(55m, venta.Total);
        Assert.Equal(EstadoVenta.Pendiente, venta.Estado);
        var historial = Assert.Single(venta.Historial);
        Assert.Null(historial.EstadoAnterior);
        Assert.Equal(EstadoVenta.Pendiente, historial.EstadoNuevo);
        Assert.Equal(7, historial.UsuarioId);
        Assert.Equal(fecha, historial.Fecha);
    }

    [Fact]
    public void Crear_convierte_fecha_sin_kind_a_utc()
    {
        var resultado = Venta.Crear(Guid.NewGuid(), 1, "123", "Cliente",
            [Detalle("01")], "A", 1, new DateTime(2026, 12, 3));

        Assert.Equal(DateTimeKind.Utc, resultado.Valor.FechaCreacion.Kind);
    }

    [Fact]
    public void Crear_rechaza_solicitud_vacia() =>
        AssertError(Venta.Crear(Guid.Empty, 1, "123", "Cliente", [Detalle("01")], "A", 1),
            nameof(Venta.SolicitudId));

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Crear_rechaza_cliente_invalido(int clienteId) =>
        AssertError(Venta.Crear(Guid.NewGuid(), clienteId, "123", "Cliente", [Detalle("01")], "A", 1),
            nameof(Venta.ClienteId));

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    public void Crear_rechaza_ci_nit_vacio(string? ciNit) =>
        AssertError(Venta.Crear(Guid.NewGuid(), 1, ciNit, "Cliente", [Detalle("01")], "A", 1),
            nameof(Venta.ClienteCiNit));

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    public void Crear_rechaza_razon_social_vacia(string? razon) =>
        AssertError(Venta.Crear(Guid.NewGuid(), 1, "123", razon, [Detalle("01")], "A", 1),
            nameof(Venta.ClienteRazonSocial));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("           ")]
    public void Crear_rechaza_iniciales_vacias(string? iniciales) =>
        AssertError(Venta.Crear(Guid.NewGuid(), 1, "123", "Cliente", [Detalle("01")], iniciales, 1),
            nameof(Venta.VendedorIniciales));

    [Theory]
    [InlineData(0)]
    [InlineData(-10)]
    public void Crear_rechaza_usuario_invalido(int usuarioId) =>
        AssertError(Venta.Crear(Guid.NewGuid(), 1, "123", "Cliente", [Detalle("01")], "A", usuarioId),
            nameof(Venta.UsuarioCreacionId));

    [Fact]
    public void Crear_rechaza_venta_sin_lineas() =>
        AssertError(Venta.Crear(Guid.NewGuid(), 1, "123", "Cliente", [], "A", 1),
            nameof(Venta.Detalles));

    [Fact]
    public void Crear_rechaza_producto_repetido() =>
        AssertError(Venta.Crear(Guid.NewGuid(), 1, "123", "Cliente",
            [Detalle("01"), Detalle("01")], "A", 1), nameof(Venta.Detalles));

    [Fact]
    public void Crear_rechaza_campos_que_exceden_la_base_de_datos()
    {
        var resultado = Venta.Crear(Guid.NewGuid(), 1, new string('1', 21),
            new string('a', 201), [Detalle("01")], new string('X', 11), 1);

        Assert.True(resultado.IsError);
        Assert.Equal(3, resultado.Errores.Count);
    }

    private static DetalleVenta Detalle(string sufijo, int cantidad = 1, decimal precio = 10m) =>
        DetalleVenta.Crear($"6750d00000000000000000{sufijo}", "Producto", cantidad, precio, 5m).Valor;

    private static void AssertError(Result<Venta> resultado, string campo)
    {
        Assert.True(resultado.IsError);
        Assert.Contains(campo, resultado.Errores.Keys);
    }
}
