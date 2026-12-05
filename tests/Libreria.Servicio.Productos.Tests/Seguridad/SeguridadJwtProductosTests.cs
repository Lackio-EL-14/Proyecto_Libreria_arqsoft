using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Libreria.Servicio.Productos.Application.Abstractions;
using Libreria.Servicio.Productos.Domain.Entities;
using Libreria.Servicio.Productos.Tests.Fakes;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;

namespace Libreria.Servicio.Productos.Tests.Seguridad;

/// <summary>US-126: el MS Productos valida el JWT y aplica permisos por endpoint.</summary>
public sealed class SeguridadJwtProductosTests : IClassFixture<SeguridadJwtProductosTests.Fabrica>
{
    private readonly HttpClient _http;

    public SeguridadJwtProductosTests(Fabrica fabrica)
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
        { "sin usuario_id", TokensDePrueba.Crear(TokensDePrueba.SubAdmin, "admin", ["Administrador"], usuarioId: null) },
        { "usuario_id inválido", TokensDePrueba.Crear(TokensDePrueba.SubAdmin, "admin", ["Administrador"], usuarioId: "invalido") },
        { "usuario_id cero", TokensDePrueba.Crear(TokensDePrueba.SubAdmin, "admin", ["Administrador"], usuarioId: "0") },
        { "usuario_id negativo", TokensDePrueba.Crear(TokensDePrueba.SubAdmin, "admin", ["Administrador"], usuarioId: "-1") }
    };

    [Theory]
    [MemberData(nameof(TokensInvalidos))]
    public async Task TokenInvalido_Responde401(string caso, string? token)
    {
        using var respuesta = await GetAsync("api/categorias/ubicaciones", token);

        Assert.True(respuesta.StatusCode == HttpStatusCode.Unauthorized, caso);
    }

    [Theory]
    [InlineData("api/categorias/ubicaciones")]
    [InlineData("api/marcas/paises")]
    public async Task Administrador_200(string ruta)
    {
        using var respuesta = await GetAsync(ruta, TokensDePrueba.Admin());

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
    }

    [Theory]
    [InlineData("api/productos")]
    [InlineData("api/categorias/ubicaciones")]
    [InlineData("api/marcas/paises")]
    [InlineData("api/historico/6750d0000000000000000001")]
    public async Task Vendedor_Responde403_EnLosCuatroControladores(string ruta)
    {
        using var respuesta = await GetAsync(ruta, TokensDePrueba.Vendedor());

        Assert.Equal(HttpStatusCode.Forbidden, respuesta.StatusCode);
    }

    [Theory]
    [InlineData("api/productos/123")]
    [InlineData("api/productos/123/edicion")]
    [InlineData("api/categorias/123")]
    [InlineData("api/marcas/123")]
    [InlineData("api/historico/123")]
    [InlineData("api/productos/6750D0000000000000000001")]
    [InlineData("api/productos?categoriaId=123")]
    [InlineData("api/productos?marcaId=123")]
    public async Task IdentificadorInvalido_Responde400(string ruta)
    {
        using var respuesta = await GetAsync(
            ruta, TokensDePrueba.Admin());

        Assert.Equal(
            HttpStatusCode.BadRequest,
            respuesta.StatusCode);
    }

    [Theory]
    [InlineData("api/productos/buscar?termino=cuaderno", true)]
    [InlineData("api/productos/buscar?termino=cuaderno", false)]
    [InlineData("api/productos/para-venta?ids=6750d0000000000000000001", true)]
    [InlineData("api/productos/para-venta?ids=6750d0000000000000000001", false)]
    public async Task ConsultasVenta_AmbosRoles_Responden200(
        string ruta, bool administrador)
    {
        var token = administrador
            ? TokensDePrueba.Admin()
            : TokensDePrueba.Vendedor();

        using var respuesta = await GetAsync(ruta, token);

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);

        using var json = JsonDocument.Parse(
            await respuesta.Content.ReadAsStringAsync());

        var producto = Assert.Single(
            json.RootElement.EnumerateArray());

        Assert.Equal("6750d0000000000000000001",
            producto.GetProperty("id").GetString());

        Assert.Equal(15m,
            producto.GetProperty("precioVenta").GetDecimal());

        Assert.Equal(150,
            producto.GetProperty("stock").GetInt32());

        if (ruta.Contains("para-venta"))
        {
            Assert.Equal(10m,
                producto.GetProperty("costoAdquisicion").GetDecimal());

            Assert.True(producto.GetProperty("estado").GetBoolean());
            Assert.Equal(6, producto.EnumerateObject().Count());
        }
        else
        {
            Assert.Equal("100 hojas",
                producto.GetProperty("descripcionEspecifica").GetString());

            Assert.False(producto.TryGetProperty(
                "costoAdquisicion", out _));

            Assert.Equal(5, producto.EnumerateObject().Count());
        }
    }

    [Theory]
    [InlineData("api/productos/buscar")]
    [InlineData("api/productos/para-venta?ids=6750d0000000000000000001")]
    public async Task ConsultasVenta_SinToken_Responden401(string ruta)
    {
        using var respuesta = await GetAsync(ruta, null);

        Assert.Equal(HttpStatusCode.Unauthorized, respuesta.StatusCode);
    }

    [Theory]
    [InlineData("api/productos/buscar")]
    [InlineData("api/productos/para-venta?ids=6750d0000000000000000001")]
    public async Task ConsultasVenta_RolNoPermitido_Responden403(string ruta)
    {
        var token = TokensDePrueba.Crear(
            Guid.NewGuid(), "otro", ["OtroRol"]);

        using var respuesta = await GetAsync(ruta, token);

        Assert.Equal(HttpStatusCode.Forbidden, respuesta.StatusCode);
    }

    [Theory]
    [InlineData("api/productos/para-venta")]
    [InlineData("api/productos/para-venta?ids=123")]
    [InlineData("api/productos/para-venta?ids=6750D0000000000000000001")]
    public async Task ParaVenta_IdsInvalidos_Responde400(string ruta)
    {
        using var respuesta = await GetAsync(
            ruta, TokensDePrueba.Vendedor());

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
    }

    [Theory]
    [InlineData("GET", "api/productos")]
    [InlineData("GET", "api/productos/formulario")]
    [InlineData("GET", "api/productos/6750d0000000000000000001")]
    [InlineData("GET", "api/productos/6750d0000000000000000001/edicion")]
    [InlineData("POST", "api/productos")]
    [InlineData("PUT", "api/productos/6750d0000000000000000001")]
    [InlineData("PATCH", "api/productos/6750d0000000000000000001/baja")]
    [InlineData("PATCH", "api/productos/6750d0000000000000000001/estado?nuevoEstado=true")]
    public async Task Vendedor_NoPuedeAdministrarInventario(
        string metodo, string ruta)
    {
        using var solicitud = new HttpRequestMessage(
            new HttpMethod(metodo), ruta);

        solicitud.Headers.Authorization =
            TokensDePrueba.Bearer(TokensDePrueba.Vendedor());

        using var respuesta = await _http.SendAsync(solicitud);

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

    /// <summary>MS Productos real con JWT de prueba y repositorio falso de productos.</summary>
    public sealed class Fabrica : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Development");
            builder.UseSetting("ConnectionStrings:ProductosDb", "mongodb://127.0.0.1:1/libreria_productos_pruebas");
            builder.UseSetting("RabbitMQ:ConsumidorHabilitado", "false");
            builder.UseSetting("RabbitMQ:PublicadorOutboxHabilitado", "false");
            builder.ConfigureTestServices(servicios =>
            {
                servicios.UsarJwtDePrueba();

                servicios.RemoveAll<IProductoRepository>();

                servicios.AddScoped<IProductoRepository>(_ =>
                {
                    var repositorio = new ProductoRepositoryFalso();

                    repositorio.Agregar(new Producto
                    {
                        Id = "6750d0000000000000000001",
                        Nombre = "Cuaderno Espiral",
                        DescripcionEspecifica = "100 hojas",
                        Estado = true,
                        Stock = 150,
                        PrecioVenta = 15m,
                        CostoAdquisicionActual = 10m
                    });

                    return repositorio;
                });
            });
        }
    }
}
