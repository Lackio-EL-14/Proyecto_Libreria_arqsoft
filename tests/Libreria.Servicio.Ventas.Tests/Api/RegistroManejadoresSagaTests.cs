using Libreria.Servicio.Ventas.Application.Models.Mensajeria.Eventos;
using Libreria.Servicio.Ventas.Application.Services;
using Microsoft.Extensions.DependencyInjection;

namespace Libreria.Servicio.Ventas.Tests.Api;

public sealed class RegistroManejadoresSagaTests : IDisposable
{
    private readonly VentasApiFactory _fabrica = new();

    [Fact]
    public void Program_registra_las_cuatro_estrategias_y_sus_bindings()
    {
        using var scope = _fabrica.Services.CreateScope();
        var despachador = scope.ServiceProvider.GetRequiredService<DespachadorEventos>();

        Assert.Equal(
            new[]
            {
                RoutingKeysSaga.StockDescontado,
                RoutingKeysSaga.StockRechazado,
                RoutingKeysSaga.StockRestaurado,
                RoutingKeysSaga.StockRestauracionFallida
            }.Order(),
            despachador.RoutingKeys.Order());
    }

    public void Dispose() => _fabrica.Dispose();
}
