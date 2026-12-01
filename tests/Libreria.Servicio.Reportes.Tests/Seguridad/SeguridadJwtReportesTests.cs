using System.Net;
using System.Net.Http.Json;
using Libreria.Servicio.Reportes.Tests.Api;

namespace Libreria.Servicio.Reportes.Tests.Seguridad;

/// <summary>
/// El MS Reportes valida el JWT de Keycloak, exige el claim usuario_id (usuario que genera el reporte, con el
/// Id puro del MS Usuarios) y aplica los roles en el servidor.
/// </summary>
public sealed class SeguridadJwtReportesTests : IDisposable
{
    private readonly ReportesApiFactory _fabrica = new();
    private readonly HttpClient _http;

    public SeguridadJwtReportesTests()
    {
        _http = _fabrica.CreateClient();
    }

    public void Dispose()
    {
        _http.Dispose();
        _fabrica.Dispose();
    }

    public static TheoryData<string, string?> TokensInvalidos() => new()
    {
        { "sin token", null },
        { "firmado con otra clave", TokensDePrueba.FirmadoConOtraClave() },
        { "vencido", TokensDePrueba.Vencido() },
        { "audiencia equivocada", TokensDePrueba.AudienciaEquivocada() },
        { "emisor equivocado", TokensDePrueba.EmisorEquivocado() },
        { "sin usuario_id", TokensDePrueba.SinUsuarioId() },
        { "usuario_id cero", TokensDePrueba.ConUsuarioId(0) },
        { "usuario_id negativo", TokensDePrueba.ConUsuarioId(-3) },
        { "usuario_id no numérico", TokensDePrueba.ConUsuarioId("a0000000-0000-0000-0000-000000000001") }
    };

    [Theory]
    [MemberData(nameof(TokensInvalidos))]
    public async Task TokenInvalido_Responde401(string caso, string? token)
    {
        using var respuesta = await EnviarAsync("api/prueba-seguridad/comprobante", token);

        Assert.True(respuesta.StatusCode == HttpStatusCode.Unauthorized, caso);
        Assert.Equal("application/problem+json", respuesta.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Vendedor_PideElComprobante_YSeTomaSuUsuarioId()
    {
        using var respuesta = await EnviarAsync("api/prueba-seguridad/comprobante", TokensDePrueba.Vendedor());

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        var usuario = await respuesta.Content.ReadFromJsonAsync<UsuarioDePrueba>();
        Assert.Equal(new UsuarioDePrueba(TokensDePrueba.UsuarioIdVendedor, "vendedor"), usuario);
    }

    [Fact]
    public async Task Administrador_PideElComprobante_200()
    {
        using var respuesta = await EnviarAsync("api/prueba-seguridad/comprobante", TokensDePrueba.Admin());

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
    }

    [Fact]
    public async Task Vendedor_NoPuedeLoDeAdministrador_403()
    {
        using var respuesta = await EnviarAsync("api/prueba-seguridad/administrador", TokensDePrueba.Vendedor());

        Assert.Equal(HttpStatusCode.Forbidden, respuesta.StatusCode);
        var problema = await respuesta.Content.ReadFromJsonAsync<Problema>();
        Assert.Equal("Su rol no tiene permiso para esta operación.", problema!.Detail);
    }

    [Fact]
    public async Task Administrador_PuedeLoDeAdministrador_200()
    {
        using var respuesta = await EnviarAsync("api/prueba-seguridad/administrador", TokensDePrueba.Admin());

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
    }

    [Fact]
    public async Task SinUsuarioId_ExplicaQueHayQueVolverAIngresar()
    {
        using var respuesta = await EnviarAsync("api/prueba-seguridad/comprobante", TokensDePrueba.SinUsuarioId());

        Assert.Equal(HttpStatusCode.Unauthorized, respuesta.StatusCode);
        var problema = await respuesta.Content.ReadFromJsonAsync<Problema>();
        Assert.Equal(
            "El token no identifica al usuario (falta usuario_id). Cierre la sesión e ingrese de nuevo.",
            problema!.Detail);
    }

    [Fact]
    public async Task Salud_NoExigeToken()
    {
        using var respuesta = await EnviarAsync("salud", token: null);

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.Contains("Reportes", await respuesta.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Swagger_PublicaElEsquemaBearer()
    {
        var documento = await _http.GetStringAsync("swagger/v1/swagger.json");

        Assert.Contains("\"bearer\"", documento);
        Assert.Contains("\"securitySchemes\"", documento);
    }

    private Task<HttpResponseMessage> EnviarAsync(string ruta, string? token)
    {
        var solicitud = new HttpRequestMessage(HttpMethod.Get, ruta);
        if (token is not null)
        {
            solicitud.Headers.Authorization = TokensDePrueba.Bearer(token);
        }

        return _http.SendAsync(solicitud);
    }

    private sealed record Problema(int Status, string Title, string? Detail);
}
