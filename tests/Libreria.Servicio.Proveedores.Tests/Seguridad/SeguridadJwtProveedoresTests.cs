using System.Net;
using System.Net.Http.Json;
using Libreria.Servicio.Proveedores.Application.Models;
using Libreria.Servicio.Proveedores.Application.Ports.Primary;
using Libreria.Servicio.Proveedores.Application.Services;
using Libreria.Servicio.Proveedores.Domain;
using Libreria.Servicio.Proveedores.Infrastructure.Seguridad;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace Libreria.Servicio.Proveedores.Tests.Seguridad;

public sealed class SeguridadJwtProveedoresTests : IClassFixture<SeguridadJwtProveedoresTests.Fabrica>
{
    private readonly HttpClient _http;

    public SeguridadJwtProveedoresTests(Fabrica fabrica)
    {
        _http = fabrica.CreateClient();
    }

    public static TheoryData<string, string?> TokensInvalidos() => new()
    {
        { "sin token", null },
        { "firma alterada", TokensDePrueba.FirmaAlterada() },
        { "firmado con otra clave", TokensDePrueba.FirmadoConOtraClave() },
        { "vencido", TokensDePrueba.Vencido() },
        { "audiencia equivocada", TokensDePrueba.AudienciaEquivocada() },
        { "emisor equivocado", TokensDePrueba.EmisorEquivocado() },
        { "sin usuario_id", TokensDePrueba.SinUsuarioId() },
        { "usuario_id cero", TokensDePrueba.ConUsuarioId(0) },
        { "usuario_id no numerico", TokensDePrueba.ConUsuarioId("abc") }
    };

    [Theory]
    [MemberData(nameof(TokensInvalidos))]
    public async Task TokenInvalido_Responde401(string caso, string? token)
    {
        using var respuesta = await GetAsync("api/proveedores", token);

        Assert.True(respuesta.StatusCode == HttpStatusCode.Unauthorized, caso);
    }

    [Fact]
    public async Task Token_without_usuario_id_returns_401_with_spanish_guidance()
    {
        using var respuesta = await GetAsync("api/proveedores", TokensDePrueba.SinUsuarioId());

        Assert.Equal(HttpStatusCode.Unauthorized, respuesta.StatusCode);
        var problema = await respuesta.Content.ReadFromJsonAsync<Problema>();
        Assert.Equal(UsuarioNoIdentificadoException.Mensaje, problema!.Detail);
    }

    [Fact]
    public async Task Administrador_Lista_200()
    {
        using var respuesta = await GetAsync("api/proveedores", TokensDePrueba.Admin());

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
    }

    [Theory]
    [InlineData("api/proveedores/0")]
    [InlineData("api/proveedores/-1")]
    public async Task Non_positive_id_returns_400(string route)
    {
        using var respuesta = await GetAsync(route, TokensDePrueba.Admin());

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
    }

    [Fact]
    public async Task Non_integer_id_returns_404()
    {
        using var respuesta = await GetAsync("api/proveedores/no-es-entero", TokensDePrueba.Admin());

        Assert.Equal(HttpStatusCode.NotFound, respuesta.StatusCode);
    }

    [Theory]
    [InlineData("api/proveedores")]
    [InlineData("api/proveedores/1")]
    public async Task Vendedor_Responde403(string ruta)
    {
        using var respuesta = await GetAsync(ruta, TokensDePrueba.Vendedor());

        Assert.Equal(HttpStatusCode.Forbidden, respuesta.StatusCode);
    }

    [Fact]
    public async Task Salud_NoExigeToken()
    {
        using var respuesta = await GetAsync("salud", token: null);

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
    }

    [Fact]
    public async Task Swagger_PublicaElEsquemaBearer()
    {
        var documento = await _http.GetStringAsync("swagger/v1/swagger.json");

        Assert.Contains("\"bearer\"", documento);
    }

    private Task<HttpResponseMessage> GetAsync(string ruta, string? token)
    {
        var solicitud = new HttpRequestMessage(HttpMethod.Get, ruta);
        if (token is not null)
        {
            solicitud.Headers.Authorization = TokensDePrueba.Bearer(token);
        }

        return _http.SendAsync(solicitud);
    }

    private sealed record Problema(int Status, string Title, string? Detail);

    public sealed class Fabrica : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Development");
            builder.UseSetting("ConnectionStrings:ProveedoresDb", "Server=127.0.0.1,1;Database=x;TrustServerCertificate=True");
            builder.ConfigureTestServices(servicios =>
            {
                servicios.UsarJwtDePrueba();
                servicios.AddScoped<IProveedorService, ProveedorServiceVacio>();
            });
        }
    }

    private sealed class ProveedorServiceVacio : IProveedorService
    {
        public Task<IReadOnlyList<ProveedorDetalle>> ListarAsync(FiltroProveedores filtro) =>
            Task.FromResult<IReadOnlyList<ProveedorDetalle>>([]);

        public Task<Result<ProveedorDetalle>> ObtenerAsync(int id) =>
            Task.FromResult(id <= 0
                ? Result<ProveedorDetalle>.Fallo(Result.Validacion(nameof(id), ProveedorService.MensajeIdInvalido))
                : Result<ProveedorDetalle>.Fallo(Result.NoEncontrado(ProveedorService.MensajeNoEncontrado)));

        public Task<Result<ProveedorDetalle>> RegistrarAsync(ProveedorInput input) => throw new NotSupportedException();
        public Task<Result<ProveedorDetalle>> ActualizarAsync(int id, ProveedorInput input) => throw new NotSupportedException();
        public Task<Result> CambiarEstadoAsync(int id, bool activo) => throw new NotSupportedException();
    }
}
