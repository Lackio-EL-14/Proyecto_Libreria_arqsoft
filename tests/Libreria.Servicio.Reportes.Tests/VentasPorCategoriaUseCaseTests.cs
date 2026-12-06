using Libreria.Servicio.Reportes.Application.Abstractions;
using Libreria.Servicio.Reportes.Application.UseCases.Reportes;
using Libreria.Servicio.Reportes.Domain;
using Libreria.Servicio.Reportes.Domain.Reportes;

namespace Libreria.Servicio.Reportes.Tests;

public sealed class VentasPorCategoriaUseCaseTests
{
    [Fact]
    public async Task Suma_detalles_por_categoria_y_excluye_ventas_anuladas()
    {
        var ventas = new VentasFalsas();
        var productos = new ProductosFalsos([
            new("p1", "Producto 1", "Libros"),
            new("p2", "Producto 2", "Útiles")]);
        var caso = new ObtenerVentasPorCategoriaUseCase(ventas, productos);

        var resultado = await caso.EjecutarAsync(new(2026, 1, 1), new(2026, 1, 31), default);

        Assert.True(resultado.IsSuccess);
        Assert.Equal(new VentasPorCategoriaReporte("Libros", 30m), resultado.Valor[0]);
        Assert.Equal(new VentasPorCategoriaReporte("Útiles", 8m), resultado.Valor[1]);
        Assert.Equal(new DateOnly(2026, 1, 1), ventas.Desde);
        Assert.Equal(new DateOnly(2026, 1, 31), ventas.Hasta);
    }

    private sealed class VentasFalsas : IVentasReportesApi
    {
        public DateOnly? Desde { get; private set; }
        public DateOnly? Hasta { get; private set; }

        public Task<Result<IReadOnlyList<VentaReporte>>> ListarAsync(DateOnly? desde, DateOnly? hasta, CancellationToken ct)
        {
            Desde = desde; Hasta = hasta;
            IReadOnlyList<VentaReporte> lista = [
                new(1, DateTime.UtcNow, 1, "", "", 38m, "Completada", ""),
                new(2, DateTime.UtcNow, 1, "", "", 40m, "Anulada", "")];
            return Task.FromResult(Result<IReadOnlyList<VentaReporte>>.Success(lista));
        }

        public Task<Result<ComprobanteReporte>> ObtenerComprobanteAsync(int ventaId, CancellationToken ct) =>
            Task.FromResult(Result<ComprobanteReporte>.Error("No usado."));

        public Task<Result<VentaDetalleReporte>> ObtenerDetalleAsync(int ventaId, CancellationToken ct)
        {
            IReadOnlyList<LineaVentaDetalleReporte> lineas = [new("p1", 30m), new("p2", 8m)];
            return Task.FromResult(Result<VentaDetalleReporte>.Success(new(ventaId, "Completada", lineas)));
        }
    }

    private sealed class ProductosFalsos(IReadOnlyList<ProductoReporte> datos) : IProductosReportesApi
    {
        public Task<Result<IReadOnlyList<ProductoReporte>>> ListarAsync(CancellationToken ct) =>
            Task.FromResult(Result<IReadOnlyList<ProductoReporte>>.Success(datos));
    }
}
