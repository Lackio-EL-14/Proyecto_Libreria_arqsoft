using Libreria.Client.Adapters.DependencyInjection;
using Libreria.Client.Clients.Common;
using Libreria.Client.DTOs.Common;
using Libreria.Client.DTOs.Proveedores;
using static Libreria.Client.Clients.Common.ConsultaHttp;

namespace Libreria.Client.Adapters.Proveedores;

public sealed class ProveedoresApiAdapter : ApiClientBase, IProveedoresApi
{
    private const string Ruta = "api/proveedores";

    private static readonly Dictionary<EstadoFiltroProveedores, string> StateQueryParams = new()
    {
        [EstadoFiltroProveedores.Inactivos] = "estado=false",
        [EstadoFiltroProveedores.Todos] = "estado="
    };

    public ProveedoresApiAdapter(IHttpClientFactory fabrica)
        : base(fabrica.CreateClient(ApiGateway.NombreCliente), "Proveedores")
    {
    }

    public async Task<IReadOnlyList<ProveedorDetalleDto>> ObtenerProveedoresAsync(
        FiltroProveedores filtro,
        CancellationToken cancellationToken = default) =>
        await LeerAsync<List<ProveedorDetalleDto>>(
            Ruta + BuildQuery(filtro),
            cancellationToken) ?? [];

    public Task<ProveedorDetalleDto?> ObtenerProveedorAsync(
        int id,
        CancellationToken cancellationToken = default) =>
        LeerOpcionalAsync<ProveedorDetalleDto>($"{Ruta}/{id}", cancellationToken);

    public Task<ResultadoApi> RegistrarProveedorAsync(
        ProveedorInput input,
        CancellationToken cancellationToken = default) =>
        EnviarPostAsync(Ruta, input, cancellationToken);

    public Task<ResultadoApi> ActualizarProveedorAsync(
        int id,
        ProveedorInput input,
        CancellationToken cancellationToken = default) =>
        EnviarPutAsync($"{Ruta}/{id}", input, cancellationToken);

    public Task<ResultadoApi> CambiarEstadoProveedorAsync(
        int id,
        bool activo,
        CancellationToken cancellationToken = default) =>
        EnviarPatchAsync(
            $"{Ruta}/{id}/estado",
            new CambioEstadoProveedorDto(activo),
            cancellationToken);

    private static string BuildQuery(FiltroProveedores filtro)
    {
        var query = Armar(
            ("busqueda", filtro.Busqueda),
            ("orden", FormatOrder(filtro.Orden)),
            ("descendente", FormatDescending(filtro.Descendente)));

        return AppendStateParam(query, StateQueryParams.GetValueOrDefault(filtro.Estado));
    }

    private static string? FormatOrder(OrdenProveedores orden) =>
        orden == OrdenProveedores.RazonSocial ? null : orden.ToString();

    private static string? FormatDescending(bool descendente) =>
        descendente ? Booleano(true) : null;

    private static string AppendStateParam(string query, string? stateParam)
    {
        if (stateParam is null)
        {
            return query;
        }

        return query.Length == 0 ? "?" + stateParam : query + "&" + stateParam;
    }
}
