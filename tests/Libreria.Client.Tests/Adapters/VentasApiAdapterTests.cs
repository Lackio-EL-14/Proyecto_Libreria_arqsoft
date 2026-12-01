using System.Net;
using System.Text.Json;
using Libreria.Client.Adapters.Ventas;
using Libreria.Client.Clients.Common;
using Libreria.Client.DTOs.Ventas;
using Libreria.Client.Tests.Clients;

namespace Libreria.Client.Tests.Adapters;

/// <summary>US-142: el adaptador arma las rutas del contrato de Ventas (sección 3.5) y traduce sus respuestas.</summary>
public sealed class VentasApiAdapterTests
{
    private const string VentaDetalleJson = """
        {"id":1,"fechaCreacion":"2026-11-25T14:00:00","clienteId":1,"clienteCiNit":"9999999",
         "clienteRazonSocial":"Universidad Mayor","total":390.00,"estado":"Completada","vendedorIniciales":"V",
         "motivoRechazo":null,"fechaAnulacion":null,"motivoAnulacion":null,"usuarioAnulacionId":null,
         "usuarioCreacionId":2,"fechaModificacion":"2026-11-25T14:00:03","usuarioModificacionId":2,"ganancia":110.00,
         "lineas":[{"id":1,"productoId":"6750d0000000000000000001","productoNombre":"Cuaderno Espiral 100 hojas",
                    "cantidad":10,"precioUnitario":15.00,"importe":150.00,"ganancia":50.00}],
         "historial":[{"estadoAnterior":null,"estadoNuevo":"Pendiente","motivo":null,"usuarioId":2,"fecha":"2026-11-25T14:00:00"},
                      {"estadoAnterior":"Pendiente","estadoNuevo":"Completada","motivo":null,"usuarioId":2,"fecha":"2026-11-25T14:00:03"}]}
        """;

    private static (VentasApiAdapter Ventas, ManejadorHttpFalso Manejador) Crear(HttpStatusCode estado, string cuerpo = "")
    {
        var manejador = new ManejadorHttpFalso(estado, cuerpo);
        return (new VentasApiAdapter(ManejadorHttpFalso.CrearFabrica(manejador)), manejador);
    }

    [Fact]
    public async Task Registrar_envia_la_solicitud_y_lee_el_Id_del_202()
    {
        var (ventas, manejador) = Crear(HttpStatusCode.Accepted, """{"id":4,"estado":"Pendiente"}""");
        var solicitud = Guid.Parse("5a000000-0000-0000-0000-000000000009");

        var (resultado, venta) = await ventas.RegistrarVentaAsync(
            new RegistrarVentaInput(solicitud, 1, [new LineaVentaInput("6750d0000000000000000001", 2)]));

        Assert.True(resultado.Exitoso);
        Assert.Equal(new VentaRegistradaDto(4, EstadosVenta.Pendiente), venta);
        Assert.Equal(HttpMethod.Post, manejador.UltimaPeticion!.Method);
        Assert.Equal("http://localhost:5080/api/ventas", manejador.UltimaPeticion.RequestUri!.AbsoluteUri);

        using var cuerpo = JsonDocument.Parse(manejador.UltimoCuerpo!);
        Assert.Equal(solicitud, cuerpo.RootElement.GetProperty("solicitudId").GetGuid());
        Assert.Equal(1, cuerpo.RootElement.GetProperty("clienteId").GetInt32());
        var linea = Assert.Single(cuerpo.RootElement.GetProperty("lineas").EnumerateArray());
        Assert.Equal("6750d0000000000000000001", linea.GetProperty("productoId").GetString());
        Assert.Equal(2, linea.GetProperty("cantidad").GetInt32());
    }

    [Fact]
    public async Task Registrar_con_errores_de_validacion_no_trae_venta()
    {
        var (ventas, _) = Crear(HttpStatusCode.BadRequest,
            """{"status":400,"title":"Uno o más datos no son válidos.","errors":{"Lineas":["La venta debe tener al menos una línea."]}}""");

        var (resultado, venta) = await ventas.RegistrarVentaAsync(new RegistrarVentaInput(Guid.NewGuid(), 1, []));

        Assert.False(resultado.Exitoso);
        Assert.Null(venta);
        // Como en los demás adaptadores, la clave llega con el prefijo "Input." que usan las vistas.
        Assert.Equal("La venta debe tener al menos una línea.", resultado.Errores["Input.Lineas"]);
    }

    [Fact]
    public async Task Registrar_sin_conexion_no_lanza_y_avisa_que_el_servicio_no_esta_disponible()
    {
        var ventas = new VentasApiAdapter(ManejadorHttpFalso.CrearFabrica(new ManejadorSinConexion()));

        var (resultado, venta) = await ventas.RegistrarVentaAsync(new RegistrarVentaInput(Guid.NewGuid(), 1, []));

        Assert.False(resultado.Exitoso);
        Assert.Null(venta);
        Assert.Contains("no está disponible", resultado.Errores[string.Empty]);
    }

    [Fact]
    public async Task El_estado_se_consulta_por_el_Id_puro()
    {
        var (ventas, manejador) = Crear(HttpStatusCode.OK, """{"id":3,"estado":"Rechazada","motivo":"Stock insuficiente."}""");

        var estado = await ventas.ObtenerEstadoAsync(3);

        Assert.Equal("http://localhost:5080/api/ventas/3/estado", manejador.UltimaPeticion!.RequestUri!.AbsoluteUri);
        Assert.Equal(new EstadoVentaDto(3, EstadosVenta.Rechazada, "Stock insuficiente."), estado);
        Assert.True(EstadosVenta.EsFinal(estado!.Estado));
    }

    [Fact]
    public async Task Una_venta_inexistente_devuelve_null()
    {
        var (ventas, _) = Crear(HttpStatusCode.NotFound);

        Assert.Null(await ventas.ObtenerVentaAsync(99));
        Assert.Null(await ventas.ObtenerEstadoAsync(99));
    }

    [Theory]
    [MemberData(nameof(Filtros))]
    public async Task El_listado_arma_la_consulta_del_contrato(FiltroVentas filtro, string urlEsperada)
    {
        var (ventas, manejador) = Crear(HttpStatusCode.OK, "[]");

        await ventas.ObtenerVentasAsync(filtro);

        Assert.Equal(HttpMethod.Get, manejador.UltimaPeticion!.Method);
        Assert.Equal(urlEsperada, manejador.UltimaPeticion.RequestUri!.AbsoluteUri);
    }

    public static TheoryData<FiltroVentas, string> Filtros() => new()
    {
        { new FiltroVentas(), "http://localhost:5080/api/ventas" },
        {
            new FiltroVentas(new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 30), EstadosVenta.Completada, OrdenVentas.Total, false),
            "http://localhost:5080/api/ventas?desde=2026-11-01&hasta=2026-11-30&estado=Completada&orden=Total&descendente=false"
        }
    };

    [Fact]
    public async Task El_detalle_trae_lineas_historial_y_bitacora_con_Ids_puros()
    {
        var (ventas, manejador) = Crear(HttpStatusCode.OK, VentaDetalleJson);

        var venta = await ventas.ObtenerVentaAsync(1);

        Assert.Equal("http://localhost:5080/api/ventas/1", manejador.UltimaPeticion!.RequestUri!.AbsoluteUri);
        Assert.NotNull(venta);
        Assert.Equal(2, venta.UsuarioCreacionId);
        Assert.Equal("6750d0000000000000000001", Assert.Single(venta.Lineas).ProductoId);
        Assert.Equal([EstadosVenta.Pendiente, EstadosVenta.Completada], venta.Historial.Select(h => h.EstadoNuevo));
    }

    [Fact]
    public async Task Anular_envia_el_motivo_por_POST()
    {
        var (ventas, manejador) = Crear(HttpStatusCode.Accepted, """{"id":1,"estado":"Anulando"}""");

        var resultado = await ventas.AnularVentaAsync(1, new AnularVentaInput("Pedido duplicado por error."));

        Assert.True(resultado.Exitoso);
        Assert.Equal(HttpMethod.Post, manejador.UltimaPeticion!.Method);
        Assert.Equal("http://localhost:5080/api/ventas/1/anular", manejador.UltimaPeticion.RequestUri!.AbsoluteUri);
        Assert.Equal("""{"motivo":"Pedido duplicado por error."}""", manejador.UltimoCuerpo);
    }

    [Fact]
    public async Task Anular_una_venta_ya_anulada_devuelve_el_mensaje_del_conflicto()
    {
        var (ventas, _) = Crear(HttpStatusCode.Conflict,
            """{"status":409,"title":"La operación entra en conflicto con el estado actual.","detail":"La venta ya fue anulada."}""");

        var resultado = await ventas.AnularVentaAsync(3, new AnularVentaInput("Motivo suficientemente largo."));

        Assert.False(resultado.Exitoso);
        Assert.Equal("La venta ya fue anulada.", resultado.Errores[string.Empty]);
    }

    [Fact]
    public async Task Con_Ventas_caido_el_listado_lanza_ServicioNoDisponible()
    {
        var (ventas, _) = Crear(HttpStatusCode.ServiceUnavailable);

        await Assert.ThrowsAsync<ServicioNoDisponibleException>(() => ventas.ObtenerVentasAsync(new FiltroVentas()));
    }
}
