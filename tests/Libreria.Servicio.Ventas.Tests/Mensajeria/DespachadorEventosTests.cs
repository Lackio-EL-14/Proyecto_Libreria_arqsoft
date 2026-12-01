using Libreria.Servicio.Ventas.Application.Services;
using Libreria.Servicio.Ventas.Domain;
using Libreria.Servicio.Ventas.Infrastructure.Mensajeria;

namespace Libreria.Servicio.Ventas.Tests.Mensajeria;

/// <summary>US-144: el despachador (contexto del patrón Strategy) elige la estrategia por routing key.</summary>
public sealed class DespachadorEventosTests
{
    [Fact]
    public async Task Elige_la_estrategia_de_la_routing_key_del_mensaje()
    {
        var registro = new RegistroDeManejo();
        var usuario = new UsuarioActualDesdeMensaje(new ContextoMensaje());
        var despachador = new DespachadorEventos(
        [
            new ManejadorDePrueba("stock.descontado", usuario, registro),
            new ManejadorDePrueba("stock.rechazado", usuario, registro),
            new ManejadorDePrueba("stock.restaurado", usuario, registro)
        ]);

        var resultado = await despachador.DespacharAsync(MensajesDePrueba.Mensaje("stock.rechazado"), CancellationToken.None);

        Assert.True(resultado.IsSuccess);
        Assert.Equal("stock.rechazado", Assert.Single(registro.Llamadas).RoutingKey);
    }

    [Fact]
    public async Task Una_routing_key_sin_estrategia_devuelve_error_sin_lanzar()
    {
        var despachador = new DespachadorEventos([]);

        var resultado = await despachador.DespacharAsync(MensajesDePrueba.Mensaje("venta.desconocida"), CancellationToken.None);

        Assert.True(resultado.IsError);
        Assert.Equal(TipoError.NoEncontrado, resultado.Tipo);
        Assert.False(despachador.TieneManejador("venta.desconocida"));
    }

    [Fact]
    public void Las_routing_keys_de_las_estrategias_son_los_bindings_de_la_cola()
    {
        var registro = new RegistroDeManejo();
        var usuario = new UsuarioActualDesdeMensaje(new ContextoMensaje());
        var despachador = new DespachadorEventos(
        [
            new ManejadorDePrueba("stock.descontado", usuario, registro),
            new ManejadorDePrueba("stock.restaurado", usuario, registro)
        ]);

        Assert.Equal(["stock.descontado", "stock.restaurado"], despachador.RoutingKeys.Order());
    }

    [Fact]
    public void Dos_estrategias_para_la_misma_routing_key_fallan_al_construir()
    {
        var registro = new RegistroDeManejo();
        var usuario = new UsuarioActualDesdeMensaje(new ContextoMensaje());

        var error = Assert.Throws<InvalidOperationException>(() => new DespachadorEventos(
        [
            new ManejadorDePrueba("stock.descontado", usuario, registro),
            new ManejadorDePrueba("stock.descontado", usuario, registro)
        ]));

        Assert.Contains("stock.descontado", error.Message);
    }
}
