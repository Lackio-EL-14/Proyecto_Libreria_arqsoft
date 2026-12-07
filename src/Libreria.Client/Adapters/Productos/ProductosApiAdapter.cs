using Libreria.Client.Adapters.DependencyInjection;
using Libreria.Client.Clients.Common;
using Libreria.Client.DTOs.Common;
using Libreria.Client.DTOs.Productos;
using static Libreria.Client.Clients.Common.ConsultaHttp;

namespace Libreria.Client.Adapters.Productos;

/// <summary>
/// Patrón Adapter (US-140): adapta el `HttpClient` «ApiGateway» a la interfaz destino
/// <see cref="IProductosApi"/>. Arma la URL, envía el token (handler de US-125) y traduce JSON,
/// `ProblemDetails` y códigos HTTP a DTOs del Front y a mensajes para la UI.
/// </summary>
public sealed class ProductosApiAdapter : ApiClientBase, IProductosApi
{
    public ProductosApiAdapter(IHttpClientFactory fabrica)
        : base(fabrica.CreateClient(ApiGateway.NombreCliente), "Productos")
    {
    }

    public async Task<IReadOnlyList<CategoriaDto>> ObtenerCategoriasAsync(string? busqueda, CancellationToken ct = default) =>
        await LeerAsync<List<CategoriaDto>>("api/categorias" + Armar(("busqueda", busqueda)), ct) ?? [];

    public async Task<IReadOnlyList<MarcaDto>> ObtenerMarcasAsync(string? nombre, CancellationToken ct = default) =>
        await LeerAsync<List<MarcaDto>>("api/marcas" + Armar(("nombre", nombre)), ct) ?? [];

    public async Task<ProductoListadoDto> ObtenerProductosAsync(
        string? busqueda,
        string? categoriaId,
        string? marcaId,
        bool? estado = null,
        string? orden = null,
        bool descendente = false,
        CancellationToken ct = default)
    {
        // El MS Productos ordena el listado (orden=nombre|categoria|marca|…, descendente=true|false).
        var url = "api/productos" + Armar(
            ("busqueda", busqueda),
            ("categoriaId", categoriaId),
            ("marcaId", marcaId),
            ("estado", estado.HasValue ? Booleano(estado.Value) : null),
            ("orden", string.IsNullOrWhiteSpace(orden) ? null : orden),
            ("descendente", descendente ? "true" : null));

        return await LeerAsync<ProductoListadoDto>(url, ct)
            ?? new ProductoListadoDto([], [], []);
    }

    public async Task<IReadOnlyList<ProductoBusquedaVentaDto>> BuscarParaVentaAsync(string termino, CancellationToken ct = default) =>
        await LeerAsync<List<ProductoBusquedaVentaDto>>("api/productos/buscar" + Armar(("termino", termino)), ct) ?? [];

    public async Task<ProductoFormularioDto> ObtenerFormularioProductoAsync(CancellationToken ct = default) =>
        await LeerAsync<ProductoFormularioDto>("api/productos/formulario", ct)
            ?? new ProductoFormularioDto([], []);

    public Task<ProductoDetalleDto?> ObtenerProductoAsync(string id, CancellationToken ct = default) =>
        LeerOpcionalAsync<ProductoDetalleDto>($"api/productos/{Uri.EscapeDataString(id)}", ct);

    public Task<ProductoEdicionDto?> ObtenerProductoParaEdicionAsync(string id, CancellationToken ct = default) =>
        LeerOpcionalAsync<ProductoEdicionDto>($"api/productos/{Uri.EscapeDataString(id)}/edicion", ct);

    public Task<ResultadoApi> RegistrarProductoAsync(ProductoInput input, CancellationToken ct = default) =>
        EnviarPostAsync("api/productos", ProductoCuerpoDto.Desde(input), ct);

    public Task<ResultadoApi> ActualizarProductoAsync(string id, ProductoInput input, CancellationToken ct = default) =>
        EnviarPutAsync($"api/productos/{Uri.EscapeDataString(id)}", ProductoCuerpoDto.Desde(input), ct);

    public Task<ResultadoApi> DarDeBajaProductoAsync(string id, CancellationToken ct = default) =>
        EnviarPatchAsync($"api/productos/{Uri.EscapeDataString(id)}/baja", ct);

    public Task<ResultadoApi> ReactivarProductoAsync(string id, CancellationToken ct = default) =>
        EnviarPatchAsync(
            $"api/productos/{Uri.EscapeDataString(id)}/estado?nuevoEstado=true",
            ct);

    public Task<HistoricoProductoDto?> ObtenerHistoricoAsync(string productoId, CancellationToken ct = default) =>
        LeerOpcionalAsync<HistoricoProductoDto>($"api/historico/{Uri.EscapeDataString(productoId)}", ct);
}
