using Libreria.Client.Tests.Clients;
using System.Net;
using System.Text.Json;
using Libreria.Client.Clients.Common;
using Libreria.Client.Adapters.Productos;
using Libreria.Client.DTOs.Productos;

namespace Libreria.Client.Tests.Adapters;
/// <summary>
/// US-113: el cliente de Productos conserva las rutas y la traducción a ResultadoApi
/// que consume el Front; solo cambia el servicio que responde detrás del gateway.
/// </summary>
public sealed class ProductosApiAdapterTests
{
    private const string Id = "6750d0000000000000000001";

    [Fact]
    public async Task La_busqueda_de_categorias_arma_la_consulta_y_lee_la_lista()
    {
        var manejador = new ManejadorHttpFalso(HttpStatusCode.OK, "[]");
        var cliente = new ProductosApiAdapter(ManejadorHttpFalso.CrearFabrica(manejador));

        var categorias = await cliente.ObtenerCategoriasAsync("  útiles escolares ");

        Assert.Empty(categorias);
        Assert.Equal(HttpMethod.Get, manejador.UltimaPeticion!.Method);
        Assert.Equal(
            "http://localhost:5080/api/categorias?busqueda=%C3%BAtiles%20escolares",
            manejador.UltimaPeticion.RequestUri!.AbsoluteUri);
    }

    [Fact]
    public async Task El_buscador_de_ventas_usa_el_endpoint_para_vendedores_y_lee_stock()
    {
        var manejador = new ManejadorHttpFalso(HttpStatusCode.OK,
            """[{"id":"6750d0000000000000000001","nombre":"Cuaderno","precioVenta":15.50,"stock":20}]""");
        var cliente = new ProductosApiAdapter(ManejadorHttpFalso.CrearFabrica(manejador));

        var producto = Assert.Single(await cliente.BuscarParaVentaAsync("  Cuaderno azul "));

        Assert.Equal(Id, producto.Id);
        Assert.Equal(20, producto.Stock);
        Assert.Equal(15.50m, producto.PrecioVenta);
        Assert.Equal("http://localhost:5080/api/productos/buscar?termino=Cuaderno%20azul",
            manejador.UltimaPeticion!.RequestUri!.AbsoluteUri);
    }

    [Fact]
    public async Task Un_producto_inexistente_devuelve_null()
    {
        var cliente = new ProductosApiAdapter(
            ManejadorHttpFalso.CrearFabrica(new ManejadorHttpFalso(HttpStatusCode.NotFound)));

        Assert.Null(await cliente.ObtenerProductoAsync(Id));
    }

    [Fact]
    public async Task Un_error_en_una_lectura_lanza_ApiClientException_en_espanol()
    {
        var cliente = new ProductosApiAdapter(
            ManejadorHttpFalso.CrearFabrica(new ManejadorHttpFalso(HttpStatusCode.InternalServerError)));

        var error = await Assert.ThrowsAsync<ApiClientException>(() => cliente.ObtenerProductosAsync(null, null, null));
        Assert.Equal("El servicio de Productos rechazó la solicitud.", error.Message);
    }

    [Fact]
    public async Task Un_403_en_una_lectura_dice_que_no_tiene_permiso()
    {
        var cliente = new ProductosApiAdapter(
            ManejadorHttpFalso.CrearFabrica(new ManejadorHttpFalso(HttpStatusCode.Forbidden)));

        var error = await Assert.ThrowsAsync<ApiClientException>(() => cliente.ObtenerProductosAsync(null, null, null));
        Assert.Equal("No tiene permiso para realizar esta operación.", error.Message);
    }

    [Theory]
    [InlineData(HttpStatusCode.BadGateway)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    [InlineData(HttpStatusCode.GatewayTimeout)]
    public async Task Un_MS_caido_en_una_lectura_lleva_a_servicio_no_disponible(HttpStatusCode estado)
    {
        var cliente = new ProductosApiAdapter(
            ManejadorHttpFalso.CrearFabrica(new ManejadorHttpFalso(estado)));

        var error = await Assert.ThrowsAsync<ServicioNoDisponibleException>(
            () => cliente.ObtenerProductoAsync(Id));

        Assert.Equal("Productos", error.Servicio);
    }

    [Fact]
    public async Task Sin_conexion_una_lectura_lleva_a_servicio_no_disponible()
    {
        var cliente = new ProductosApiAdapter(ManejadorHttpFalso.CrearFabrica(new ManejadorSinConexion()));

        await Assert.ThrowsAsync<ServicioNoDisponibleException>(() => cliente.ObtenerMarcasAsync(null));
    }

    [Fact]
    public async Task El_cambio_de_estado_usa_patch_con_el_estado_en_la_consulta()
    {
        var manejador = new ManejadorHttpFalso(HttpStatusCode.NoContent);
        var cliente = new ProductosApiAdapter(ManejadorHttpFalso.CrearFabrica(manejador));

        var resultado = await cliente.ReactivarProductoAsync(Id);

        Assert.True(resultado.Exitoso);
        Assert.Equal(HttpMethod.Patch, manejador.UltimaPeticion!.Method);
        Assert.Equal($"/api/productos/{Id}/estado", manejador.UltimaPeticion.RequestUri!.AbsolutePath);
        Assert.Equal("?nuevoEstado=true", manejador.UltimaPeticion.RequestUri.Query);
    }

    [Fact]
    public async Task Un_400_con_errores_por_campo_llega_al_resultado()
    {
        var cliente = new ProductosApiAdapter(ManejadorHttpFalso.CrearFabrica(
            new ManejadorHttpFalso(HttpStatusCode.BadRequest, """{"Input.Nombre":"El nombre es obligatorio."}""")));

        var resultado = await cliente.RegistrarProductoAsync(new ProductoInput());

        Assert.False(resultado.Exitoso);
        Assert.Equal("El nombre es obligatorio.", resultado.Errores["Input.Nombre"]);
    }

    [Fact]
    public async Task Un_400_con_ValidationProblemDetails_llega_con_la_clave_del_formulario()
    {
        const string cuerpo = """
            {"title":"One or more validation errors occurred.","status":400,
             "errors":{"Nombre":["El nombre es obligatorio."],"$.categoriaId":["Seleccione una categoría."]}}
            """;
        var cliente = new ProductosApiAdapter(ManejadorHttpFalso.CrearFabrica(
            new ManejadorHttpFalso(HttpStatusCode.BadRequest, cuerpo)));

        var resultado = await cliente.RegistrarProductoAsync(new ProductoInput());

        Assert.False(resultado.Exitoso);
        Assert.Equal("El nombre es obligatorio.", resultado.Errores["Input.Nombre"]);
        Assert.Equal("Seleccione una categoría.", resultado.Errores["Input.CategoriaId"]);
    }

    [Fact]
    public async Task Un_409_devuelve_el_mensaje_del_servicio()
    {
        var cliente = new ProductosApiAdapter(ManejadorHttpFalso.CrearFabrica(
            new ManejadorHttpFalso(HttpStatusCode.Conflict, """{"mensaje":"Ya existe un producto con ese nombre."}""")));

        var resultado = await cliente.RegistrarProductoAsync(new ProductoInput());

        Assert.False(resultado.Exitoso);
        Assert.Equal("Ya existe un producto con ese nombre.", resultado.Errores[string.Empty]);
    }

    [Fact]
    public async Task Un_404_sin_mensaje_en_una_escritura_es_NoEncontrado()
    {
        var cliente = new ProductosApiAdapter(
            ManejadorHttpFalso.CrearFabrica(new ManejadorHttpFalso(HttpStatusCode.NotFound)));

        var resultado = await cliente.DarDeBajaProductoAsync(Id);

        Assert.True(resultado.NoEncontrado);
    }

    [Fact]
    public async Task Sin_conexion_una_escritura_no_lanza_y_nombra_al_servicio()
    {
        var cliente = new ProductosApiAdapter(ManejadorHttpFalso.CrearFabrica(new ManejadorSinConexion()));

        var resultado = await cliente.ActualizarProductoAsync(Id, new ProductoInput());

        Assert.False(resultado.Exitoso);
        Assert.Contains("servicio de Productos", resultado.Errores[string.Empty]);
    }


    [Fact]
    public async Task El_orden_del_listado_viaja_al_microservicio()
    {
        var manejador = new ManejadorHttpFalso(HttpStatusCode.OK, """{"productos":[],"categorias":[],"marcas":[]}""");
        var cliente = new ProductosApiAdapter(ManejadorHttpFalso.CrearFabrica(manejador));

        await cliente.ObtenerProductosAsync(null, null, null, true, "precio", descendente: true);

        Assert.Equal("?estado=true&orden=precio&descendente=true", manejador.UltimaPeticion!.RequestUri!.Query);
    }

    [Fact]
    public async Task Listado_productos_usa_ids_mongo_en_los_filtros()
    {
        var categoriaId =
            "aaaaaaaaaaaaaaaaaaaaaaaa";

        var marcaId =
            "bbbbbbbbbbbbbbbbbbbbbbbb";

        const string cuerpo = """
            {
              "productos": [],
              "categorias": [],
              "marcas": []
            }
            """;

        var manejador =
            new ManejadorHttpFalso(
                HttpStatusCode.OK,
                cuerpo);

        var cliente =
            new ProductosApiAdapter(
                ManejadorHttpFalso.CrearFabrica(manejador));

        var resultado =
            await cliente.ObtenerProductosAsync(
                "  cuaderno  ",
                categoriaId,
                marcaId);

        Assert.Empty(resultado.Productos);

        Assert.Equal(
            HttpMethod.Get,
            manejador.UltimaPeticion!.Method);

        Assert.Equal(
            "http://localhost:5080/api/productos"
            + "?busqueda=cuaderno"
            + $"&categoriaId={categoriaId}"
            + $"&marcaId={marcaId}",
            manejador.UltimaPeticion.RequestUri!.AbsoluteUri);
    }


    [Fact]
    public async Task Listado_productos_envia_filtro_de_estado()
    {
        const string cuerpo = """
            {
              "productos": [],
              "categorias": [],
              "marcas": []
            }
            """;

        var manejador =
            new ManejadorHttpFalso(
                HttpStatusCode.OK,
                cuerpo);

        var cliente =
            new ProductosApiAdapter(
                ManejadorHttpFalso.CrearFabrica(manejador));

        var resultado =
            await cliente.ObtenerProductosAsync(
                null,
                null,
                null,
                false);

        Assert.Empty(resultado.Productos);

        Assert.Equal(
            HttpMethod.Get,
            manejador.UltimaPeticion!.Method);

        Assert.Equal(
            "?estado=false",
            manejador.UltimaPeticion.RequestUri!.Query);
    }

    [Fact]
    public async Task Reactivar_producto_usa_patch_de_estado_true()
    {
        var manejador =
            new ManejadorHttpFalso(
                HttpStatusCode.NoContent);

        var cliente =
            new ProductosApiAdapter(
                ManejadorHttpFalso.CrearFabrica(manejador));

        var resultado =
            await cliente.ReactivarProductoAsync(Id);

        Assert.True(resultado.Exitoso);

        Assert.Equal(
            HttpMethod.Patch,
            manejador.UltimaPeticion!.Method);

        Assert.Equal(
            $"/api/productos/{Id}/estado",
            manejador.UltimaPeticion.RequestUri!.AbsolutePath);

        Assert.Equal(
            "?nuevoEstado=true",
            manejador.UltimaPeticion.RequestUri.Query);
    }

    [Fact]
    public async Task Registrar_producto_envia_ids_de_categoria_y_marca_como_texto()
    {
        var manejador = new ManejadorHttpFalso(HttpStatusCode.Created);
        var cliente = new ProductosApiAdapter(ManejadorHttpFalso.CrearFabrica(manejador));
        var input = new ProductoInput
        {
            Nombre = "Cuaderno",
            CategoriaId = "6750ca000000000000000001",
            MarcaId = "6750b0000000000000000001",
            Stock = 10,
            PrecioVenta = 15m,
            CostoAdquisicion = 10m
        };

        var resultado = await cliente.RegistrarProductoAsync(input);

        Assert.True(resultado.Exitoso);
        Assert.Equal(HttpMethod.Post, manejador.UltimaPeticion!.Method);
        Assert.Equal("/api/productos", manejador.UltimaPeticion.RequestUri!.AbsolutePath);
        using var cuerpo = JsonDocument.Parse(manejador.UltimoCuerpo!);
        Assert.Equal(input.CategoriaId, cuerpo.RootElement.GetProperty("categoriaId").GetString());
        Assert.Equal(input.MarcaId, cuerpo.RootElement.GetProperty("marcaId").GetString());
    }

    [Fact]
    public async Task Detalle_producto_lee_id_mongo_y_auditoria_entera()
    {
        const string cuerpo = """
            {"id":"6750d0000000000000000001","nombre":"Cuaderno",
             "categoriaId":"6750ca000000000000000001","categoria":"Material escolar",
             "marcaId":"6750b0000000000000000001","marca":"Faber-Castell",
             "descripcionEspecifica":null,"esPerecedero":false,"fechaVencimiento":null,
             "stock":10,"precioVenta":15,"costoAdquisicionActual":10,
             "usuarioCreacionId":1,"fechaCreacion":"2026-12-01T00:00:00Z",
             "usuarioModificacionId":2,"fechaModificacion":"2026-12-02T00:00:00Z"}
            """;
        var manejador = new ManejadorHttpFalso(HttpStatusCode.OK, cuerpo);
        var cliente = new ProductosApiAdapter(ManejadorHttpFalso.CrearFabrica(manejador));

        var producto = await cliente.ObtenerProductoAsync(Id);

        Assert.NotNull(producto);
        Assert.Equal(Id, producto.Id);
        Assert.Equal(1, producto.UsuarioCreacionId);
        Assert.Equal(2, producto.UsuarioModificacionId);
        Assert.Equal($"/api/productos/{Id}", manejador.UltimaPeticion!.RequestUri!.AbsolutePath);
    }

    [Fact]
    public async Task Historico_producto_consulta_por_id_mongo()
    {
        const string cuerpo = """
            {"id":"6750d0000000000000000001","nombre":"Cuaderno","activo":true,"historial":[]}
            """;
        var manejador = new ManejadorHttpFalso(HttpStatusCode.OK, cuerpo);
        var cliente = new ProductosApiAdapter(ManejadorHttpFalso.CrearFabrica(manejador));

        var historico = await cliente.ObtenerHistoricoAsync(Id);

        Assert.NotNull(historico);
        Assert.Equal(Id, historico.Id);
        Assert.Equal($"/api/historico/{Id}", manejador.UltimaPeticion!.RequestUri!.AbsolutePath);
    }
}
