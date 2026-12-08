using Libreria.Servicio.Productos.Application.Mensajeria;
using Libreria.Servicio.Productos.Domain;
using Libreria.Servicio.Productos.Infrastructure.Mensajeria;

namespace Libreria.Servicio.Productos.Tests.Mensajeria;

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
            new ManejadorDePrueba("venta.registrada", usuario, registro),
            new ManejadorDePrueba("venta.anulacion_solicitada", usuario, registro),
            new ManejadorDePrueba("venta.completada", usuario, registro)
        ]);

        var resultado = await despachador.DespacharAsync(MensajesDePrueba.Mensaje("venta.anulacion_solicitada"), CancellationToken.None);

        Assert.True(resultado.IsSuccess);
        Assert.Equal("venta.anulacion_solicitada", Assert.Single(registro.Llamadas).RoutingKey);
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
            new ManejadorDePrueba("venta.registrada", usuario, registro),
            new ManejadorDePrueba("venta.completada", usuario, registro)
        ]);

        Assert.Equal(["venta.completada", "venta.registrada"], despachador.RoutingKeys.Order());
    }

    [Fact]
    public void Dos_estrategias_para_la_misma_routing_key_fallan_al_construir()
    {
        var registro = new RegistroDeManejo();
        var usuario = new UsuarioActualDesdeMensaje(new ContextoMensaje());

        var error = Assert.Throws<InvalidOperationException>(() => new DespachadorEventos(
        [
            new ManejadorDePrueba("venta.registrada", usuario, registro),
            new ManejadorDePrueba("venta.registrada", usuario, registro)
        ]));

        Assert.Contains("venta.registrada", error.Message);
    }
}
