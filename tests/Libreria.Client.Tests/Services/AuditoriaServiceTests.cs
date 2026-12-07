using System.Net;
using Libreria.Client.Adapters.Usuarios;
using Libreria.Client.DTOs.Productos;
using Libreria.Client.Services.Auditoria;
using Libreria.Client.Tests.Clients;

namespace Libreria.Client.Tests.Services;

/// <summary>
/// US-166: la bitácora de todos los MS guarda el Id puro del usuario en el MS Usuarios (claim
/// <c>usuario_id</c>). Los nombres se piden a <c>api/usuarios/nombres?ids=1,2</c>; si Usuarios falla, la
/// página no se cae y muestra «Usuario no disponible».
/// </summary>
public sealed class AuditoriaServiceTests
{
    private const int Admin = 1;
    private const int Vendedor = 2;
    private static readonly DateTime Alta = new(2026, 11, 14, 10, 0, 0);
    private static readonly DateTime Cambio = new(2026, 11, 15, 9, 30, 0);

    private static (AuditoriaService Servicio, ManejadorHttpFalso Manejador) Crear(HttpStatusCode estado, string cuerpo = "")
    {
        var manejador = new ManejadorHttpFalso(estado, cuerpo);
        var usuarios = new UsuariosApiAdapter(ManejadorHttpFalso.CrearFabrica(manejador));
        return (new AuditoriaService(usuarios), manejador);
    }

    [Fact]
    public async Task Resuelve_los_nombres_por_Id_puro()
    {
        var (servicio, manejador) = Crear(HttpStatusCode.OK,
            """{"1":"Administrador Sistema","2":"Vendedor Mostrador"}""");

        var auditoria = await servicio.ObtenerAsync(Admin, Alta, Vendedor, Cambio);

        Assert.Equal(
            "http://localhost:5080/api/usuarios/nombres?ids=1&ids=2",
            manejador.UltimaPeticion!.RequestUri!.AbsoluteUri);
        Assert.Equal("Administrador Sistema", auditoria.CreadoPor);
        Assert.Equal(Alta, auditoria.FechaCreacion);
        Assert.Equal("Vendedor Mostrador", auditoria.ModificadoPor);
        Assert.Equal(Cambio, auditoria.FechaModificacion);
    }

    [Fact]
    public async Task Si_Usuarios_rechaza_la_consulta_muestra_usuario_no_disponible()
    {
        var (servicio, _) = Crear(HttpStatusCode.BadRequest,
            """{"title":"Solicitud inválida.","detail":"Los identificadores deben ser números positivos."}""");

        var auditoria = await servicio.ObtenerAsync(Admin, Alta, null, null);

        Assert.Equal("Usuario no disponible", auditoria.CreadoPor);
        Assert.Null(auditoria.ModificadoPor);
    }

    [Fact]
    public async Task Sin_modificacion_no_muestra_fecha_de_modificacion()
    {
        var (servicio, _) = Crear(HttpStatusCode.OK, """{"1":"Administrador Sistema"}""");

        var auditoria = await servicio.ObtenerAsync(Admin, Alta, null, Cambio);

        Assert.Null(auditoria.ModificadoPor);
        Assert.Null(auditoria.FechaModificacion);
    }

    [Fact]
    public async Task Sin_usuarios_no_llama_al_servicio()
    {
        var (servicio, manejador) = Crear(HttpStatusCode.OK, "{}");

        var auditoria = await servicio.ObtenerAsync(null, Alta, null, null);

        Assert.Null(manejador.UltimaPeticion);
        Assert.Null(auditoria.CreadoPor);
    }

    [Fact]
    public async Task Historico_resuelve_el_Id_del_usuario_a_nombre()
    {
        var (servicio, manejador) = Crear(HttpStatusCode.OK, """{"1":"Administrador Sistema"}""");

        var historial = new[]
        {
            new HistoricoCostoDto(Alta, 11m, 10m, 1m, null, "Prueba US-166", "1")
        };

        var registro = Assert.Single(await servicio.ResolverUsuariosHistoricoAsync(historial));

        Assert.Equal("Administrador Sistema", registro.RegistradoPor);
        Assert.Contains("ids=1", manejador.UltimaPeticion!.RequestUri!.Query);
    }

    [Fact]
    public async Task Historico_deja_tal_cual_un_valor_que_no_es_un_Id_puro()
    {
        var (servicio, manejador) = Crear(HttpStatusCode.OK, "{}");
        var sub = "a0000000-0000-0000-0000-000000000001";

        var registro = Assert.Single(await servicio.ResolverUsuariosHistoricoAsync(
            [new HistoricoCostoDto(Alta, 11m, 10m, 1m, null, "Prueba US-166", sub)]));

        Assert.Equal(sub, registro.RegistradoPor);
        Assert.Null(manejador.UltimaPeticion);
    }
}
