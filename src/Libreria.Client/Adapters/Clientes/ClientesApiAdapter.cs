using Libreria.Client.Adapters.DependencyInjection;
using Libreria.Client.Clients.Common;
using Libreria.Client.DTOs.Clientes;
using Libreria.Client.DTOs.Common;
using static Libreria.Client.Clients.Common.ConsultaHttp;

namespace Libreria.Client.Adapters.Clientes;

public sealed class ClientesApiAdapter : ApiClientBase, IClientesApi
{
    private const string Ruta = "api/clientes";

    private static readonly Dictionary<EstadoFiltroClientes, string> StateQueryParams = new()
    {
        [EstadoFiltroClientes.Inactivos] = "estado=false",
        [EstadoFiltroClientes.Todos] = "estado="
    };

    public ClientesApiAdapter(IHttpClientFactory fabrica)
        : base(fabrica.CreateClient(ApiGateway.NombreCliente), "Clientes")
    {
    }

    public async Task<IReadOnlyList<ClienteDetalleDto>> ObtenerClientesAsync(
        FiltroClientes filtro,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(filtro);
        return await LeerAsync<List<ClienteDetalleDto>>(Ruta + BuildQuery(filtro), ct) ?? [];
    }

    public Task<ClienteDetalleDto?> ObtenerClienteAsync(int id, CancellationToken ct = default) =>
        LeerOpcionalAsync<ClienteDetalleDto>($"{Ruta}/{id}", ct);

    public Task<ResultadoApi> RegistrarClienteAsync(ClienteInput input, CancellationToken ct = default) =>
        EnviarPostAsync(Ruta, input, ct);

    public Task<ResultadoApi> ActualizarClienteAsync(int id, ClienteInput input, CancellationToken ct = default) =>
        EnviarPutAsync($"{Ruta}/{id}", input, ct);

    public Task<ResultadoApi> CambiarEstadoClienteAsync(int id, bool activo, CancellationToken ct = default) =>
        EnviarPatchAsync($"{Ruta}/{id}/estado", new CambioEstadoClienteDto(activo), ct);

    private static string BuildQuery(FiltroClientes filtro)
    {
        var query = Armar(
            ("busqueda", filtro.Busqueda),
            ("orden", FormatOrder(filtro.Orden)),
            ("descendente", FormatDescending(filtro.Descendente)));

        return AppendStateParam(query, StateQueryParams.GetValueOrDefault(filtro.Estado));
    }

    private static string? FormatOrder(OrdenClientes orden) =>
        orden == OrdenClientes.RazonSocial ? null : orden.ToString();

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
