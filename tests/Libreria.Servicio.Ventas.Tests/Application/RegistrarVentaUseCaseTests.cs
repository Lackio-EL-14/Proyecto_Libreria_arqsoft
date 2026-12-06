using System.Text.Json;
using Libreria.Servicio.Ventas.Application.Models.Mensajeria.Eventos;
using Libreria.Servicio.Ventas.Application.Models.Ventas;
using Libreria.Servicio.Ventas.Application.Ports.Secondary;
using Libreria.Servicio.Ventas.Application.UseCases.Ventas;
using Libreria.Servicio.Ventas.Domain;
using Libreria.Servicio.Ventas.Tests.Fakes;

namespace Libreria.Servicio.Ventas.Tests.Application;

public sealed class RegistrarVentaUseCaseTests
{
    [Fact]
    public async Task Registra_copias_vigentes_y_evento_en_outbox()
    {
        var escenario = new Escenario();

        var resultado = await escenario.Caso.EjecutarAsync(Input());

        Assert.True(resultado.IsSuccess);
        Assert.Equal("Pendiente", resultado.Valor.Estado);
        var venta = await escenario.Repositorio.ObtenerPorIdAsync(resultado.Valor.Id);
        Assert.Equal("Universidad Mayor", venta!.ClienteRazonSocial);
        var detalle = Assert.Single(venta.Detalles);
        Assert.Equal("Cuaderno Espiral 100 hojas", detalle.ProductoNombre);
        Assert.Equal(15m, detalle.PrecioUnitario);
        Assert.Equal(10m, detalle.CostoUnitario);

        var salida = Assert.Single(escenario.Outbox.Mensajes);
        Assert.Equal(RoutingKeysSaga.VentaRegistrada, salida.RoutingKey);
        var evento = JsonSerializer.Deserialize<VentaRegistrada>(
            salida.ContenidoJson,
            new JsonSerializerOptions(JsonSerializerDefaults.Web));
        Assert.Equal(resultado.Valor.Id, evento!.VentaId);
        Assert.Equal(1, evento.UsuarioId);
        Assert.Equal("admin", evento.NombreUsuario);
        Assert.Equal(2, Assert.Single(evento.Lineas).Cantidad);
    }

    [Fact]
    public async Task Repetir_solicitud_devuelve_misma_venta_sin_duplicar_evento_ni_consultas()
    {
        var escenario = new Escenario();
        var input = Input();

        var primera = await escenario.Caso.EjecutarAsync(input);
        var segunda = await escenario.Caso.EjecutarAsync(input);

        Assert.Equal(primera.Valor, segunda.Valor);
        Assert.Single(escenario.Outbox.Mensajes);
        Assert.Equal(1, escenario.Clientes.Consultas);
        Assert.Equal(1, escenario.Productos.Consultas);
    }

    [Fact]
    public async Task Producto_ausente_devuelve_validacion_y_no_persiste()
    {
        var escenario = new Escenario();
        escenario.Productos.Resultado =
            Result<IReadOnlyList<ProductoParaVenta>>.Exito([]);

        var resultado = await escenario.Caso.EjecutarAsync(Input());

        Assert.Equal(TipoError.Validacion, resultado.Tipo);
        Assert.Contains("no existe", resultado.Errors().Single(), StringComparison.OrdinalIgnoreCase);
        Assert.Empty(escenario.Outbox.Mensajes);
    }

    [Fact]
    public async Task Dependencia_caida_devuelve_no_disponible()
    {
        var escenario = new Escenario();
        escenario.Clientes.Resultado = Result<ClienteParaVenta>.Fallo(
            Result.NoDisponible("Clientes no está disponible."));

        var resultado = await escenario.Caso.EjecutarAsync(Input());

        Assert.Equal(TipoError.NoDisponible, resultado.Tipo);
        Assert.Empty(escenario.Outbox.Mensajes);
    }

    [Fact]
    public async Task Datos_invalidos_se_rechazan_antes_de_consultar_otros_servicios()
    {
        var escenario = new Escenario();
        var input = new RegistrarVentaInput(
            Guid.Empty,
            0,
            [new LineaVentaInput("incorrecto", 0)]);

        var resultado = await escenario.Caso.EjecutarAsync(input);

        Assert.Equal(TipoError.Validacion, resultado.Tipo);
        Assert.Equal(0, escenario.Clientes.Consultas);
        Assert.Equal(0, escenario.Productos.Consultas);
    }

    private static RegistrarVentaInput Input(Guid? solicitudId = null) => new(
        solicitudId ?? Guid.NewGuid(),
        1,
        [new LineaVentaInput(ProductosPortFalso.ProductoId, 2)]);

    private sealed class Escenario
    {
        public VentaRepositoryFalso Repositorio { get; } = new();
        public ClientesPortFalso Clientes { get; } = new();
        public ProductosPortFalso Productos { get; } = new();
        public OutboxEnMemoria Outbox { get; } = new();
        public RegistrarVentaUseCase Caso { get; }

        public Escenario()
        {
            Caso = new RegistrarVentaUseCase(
                new VentaRepositoryFactoryFalsa(Repositorio),
                new UnidadDeTrabajoDirecta(),
                Outbox,
                new UsuarioActualFalso(),
                Clientes,
                Productos);
        }
    }
}
