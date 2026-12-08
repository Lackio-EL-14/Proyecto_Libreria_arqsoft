using Libreria.Servicio.Ventas.Application.Facades;
using Libreria.Servicio.Ventas.Application.Models.Ventas;
using Libreria.Servicio.Ventas.Domain;
using Libreria.Servicio.Ventas.Tests.Fakes;

namespace Libreria.Servicio.Ventas.Tests.Application;

public sealed class VentaConsultasFacadeTests
{
    private readonly VentaConsultasFacade _fachada = new(
        new VentaRepositoryFactoryFalsa(new VentaRepositoryFalso()));

    [Fact]
    public async Task Listado_aplica_fechas_estado_y_orden_validados()
    {
        var resultado = await _fachada.ListarAsync(new FiltroVentasInput(
            new DateOnly(2026, 12, 1),
            new DateOnly(2026, 12, 1),
            "  completada  ",
            "cliente",
            false));

        Assert.True(resultado.IsSuccess);
        var venta = Assert.Single(resultado.Valor);
        Assert.Equal(1, venta.Id);
        Assert.Equal("Completada", venta.Estado);
    }

    [Fact]
    public async Task Filtro_invalido_devuelve_Result_de_validacion()
    {
        var resultado = await _fachada.ListarAsync(new FiltroVentasInput(
            new DateOnly(2026, 12, 2),
            new DateOnly(2026, 12, 1),
            "inventado",
            "aleatorio"));

        Assert.True(resultado.IsError);
        Assert.Equal(TipoError.Validacion, resultado.Tipo);
        Assert.Equal(3, resultado.Errores.Count);
    }

    [Fact]
    public async Task Detalle_oculta_ganancia_al_vendedor_y_la_muestra_al_administrador()
    {
        var vendedor = await _fachada.ObtenerDetalleAsync(1, incluirGanancia: false);
        var administrador = await _fachada.ObtenerDetalleAsync(1, incluirGanancia: true);

        Assert.Null(vendedor.Valor.Ganancia);
        Assert.Null(Assert.Single(vendedor.Valor.Lineas).Ganancia);
        Assert.Equal(5m, administrador.Valor.Ganancia);
        Assert.Equal(5m, Assert.Single(administrador.Valor.Lineas).Ganancia);
        Assert.Equal(2, administrador.Valor.Historial.Count);
    }

    [Fact]
    public async Task Comprobante_incluye_iniciales_y_rechaza_venta_pendiente()
    {
        var completada = await _fachada.ObtenerComprobanteAsync(1);
        var pendiente = await _fachada.ObtenerComprobanteAsync(2);

        Assert.Equal("AP", completada.Valor.VendedorIniciales);
        Assert.Equal("Completada", completada.Valor.Estado);
        Assert.True(pendiente.IsError);
        Assert.Equal(TipoError.Conflicto, pendiente.Tipo);
    }

    [Fact]
    public async Task Identificador_inexistente_devuelve_no_encontrado()
    {
        var resultado = await _fachada.ObtenerDetalleAsync(999, incluirGanancia: true);

        Assert.True(resultado.IsError);
        Assert.Equal(TipoError.NoEncontrado, resultado.Tipo);
    }
}
