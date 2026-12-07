using Libreria.Servicio.Reportes.Application.Abstractions;
using Libreria.Servicio.Reportes.Application.UseCases.Reportes;
using Libreria.Servicio.Reportes.Domain;
using Libreria.Servicio.Reportes.Domain.Reportes;

namespace Libreria.Servicio.Reportes.Tests;

public sealed class VentasPorClienteUseCaseTests
{
    [Fact]
    public async Task Suma_por_cliente_excluye_estados_invalidos_y_ordena_por_monto()
    {
        var ventas = new VentasFalsas([
            new(1, DateTime.UtcNow, 10, "", "Viejo", 20m, "Completada", "A"),
            new(2, DateTime.UtcNow, 10, "", "Viejo", 5m, "Anulada", "A"),
            new(3, DateTime.UtcNow, 20, "", "Otro", 50m, "Completada", "B"),
            new(4, DateTime.UtcNow, 30, "", "Fuera", 99m, "Rechazada", "C")]);
        var clientes = new ClientesFalsos([new(10, "", "Cliente A"), new(20, "", "Cliente B")]);
        var caso = new ObtenerVentasPorClienteUseCase(ventas, clientes);

        var resultado = await caso.EjecutarAsync(new(2026, 1, 1), new(2026, 1, 31), "Monto", true, default);

        Assert.True(resultado.IsSuccess);
        Assert.Equal([20, 10], resultado.Valor.Select(v => v.ClienteId));
        Assert.Equal([50m, 20m], resultado.Valor.Select(v => v.Monto));
        Assert.Equal(new DateOnly(2026, 1, 1), ventas.Desde);
        Assert.Equal(new DateOnly(2026, 1, 31), ventas.Hasta);
    }

    [Fact]
    public async Task Solo_cuentan_las_ventas_confirmadas_por_la_saga()
    {
        var ventas = new VentasFalsas([
            new(1, DateTime.UtcNow, 10, "", "A", 20m, "Completada", "A"),
            new(2, DateTime.UtcNow, 10, "", "A", 7m, "Anulando", "A"),
            new(3, DateTime.UtcNow, 10, "", "A", 100m, "Pendiente", "A")]);
        var clientes = new ClientesFalsos([new(10, "", "Cliente A")]);
        var caso = new ObtenerVentasPorClienteUseCase(ventas, clientes);

        var resultado = await caso.EjecutarAsync(new(2026, 1, 1), new(2026, 1, 31), "Monto", true, default);

        Assert.True(resultado.IsSuccess);
        Assert.Equal(27m, Assert.Single(resultado.Valor).Monto);
    }

    private sealed class VentasFalsas(IReadOnlyList<VentaReporte> datos) : IVentasReportesApi
    {
        public DateOnly? Desde { get; private set; }
        public DateOnly? Hasta { get; private set; }
        public Task<Result<IReadOnlyList<VentaReporte>>> ListarAsync(DateOnly? desde, DateOnly? hasta, CancellationToken ct)
        {
            Desde = desde; Hasta = hasta;
            return Task.FromResult(Result<IReadOnlyList<VentaReporte>>.Success(datos));
        }
        public Task<Result<ComprobanteReporte>> ObtenerComprobanteAsync(int ventaId, CancellationToken ct) =>
            Task.FromResult(Result<ComprobanteReporte>.Error("No usado."));
        public Task<Result<VentaDetalleReporte>> ObtenerDetalleAsync(int ventaId, CancellationToken ct) =>
            Task.FromResult(Result<VentaDetalleReporte>.Error("No usado."));
    }

    private sealed class ClientesFalsos(IReadOnlyList<ClienteReporte> datos) : IClientesReportesApi
    {
        public Task<Result<IReadOnlyList<ClienteReporte>>> ListarAsync(CancellationToken ct) =>
            Task.FromResult(Result<IReadOnlyList<ClienteReporte>>.Success(datos));
    }
}
