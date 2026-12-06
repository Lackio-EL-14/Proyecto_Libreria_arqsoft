using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Libreria.Servicio.Ventas.Application.Ports.Secondary;
using Libreria.Servicio.Ventas.Domain;
using Polly.CircuitBreaker;
using Polly.Timeout;

namespace Libreria.Servicio.Ventas.Infrastructure.Http;

internal static class RespuestaDependencia
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public const string MensajeClientesNoDisponible =
        "El servicio de Clientes no está disponible. Intente nuevamente.";
    public const string MensajeProductosNoDisponible =
        "El servicio de Productos no está disponible. Intente nuevamente.";

    public static async Task<T?> LeerAsync<T>(HttpResponseMessage respuesta, CancellationToken ct) =>
        await respuesta.Content.ReadFromJsonAsync<T>(Json, ct);

    public static bool EsFallaDeServicio(Exception ex, CancellationToken ct) =>
        ex is HttpRequestException or TimeoutRejectedException or BrokenCircuitException
        || ex is TaskCanceledException && !ct.IsCancellationRequested;
}

public sealed class ClientesHttpAdapter(HttpClient http) : IClientesPort
{
    public async Task<Result<ClienteParaVenta>> ObtenerAsync(
        int clienteId,
        CancellationToken cancellationToken = default)
    {
        try
        {
            using var respuesta = await http.GetAsync($"api/clientes/{clienteId}", cancellationToken);
            if (respuesta.IsSuccessStatusCode)
            {
                var cliente = await RespuestaDependencia.LeerAsync<ClienteParaVenta>(respuesta, cancellationToken);
                return cliente is null
                    ? Result<ClienteParaVenta>.Fallo(Result.NoDisponible(
                        RespuestaDependencia.MensajeClientesNoDisponible))
                    : Result<ClienteParaVenta>.Exito(cliente);
            }

            return respuesta.StatusCode switch
            {
                HttpStatusCode.NotFound => Result<ClienteParaVenta>.Fallo(
                    Result.NoEncontrado("El cliente no existe.")),
                _ => Result<ClienteParaVenta>.Fallo(
                    Result.NoDisponible(RespuestaDependencia.MensajeClientesNoDisponible))
            };
        }
        catch (Exception ex) when (RespuestaDependencia.EsFallaDeServicio(ex, cancellationToken))
        {
            return Result<ClienteParaVenta>.Fallo(
                Result.NoDisponible(RespuestaDependencia.MensajeClientesNoDisponible));
        }
    }
}

public sealed class ProductosHttpAdapter(HttpClient http) : IProductosPort
{
    public async Task<Result<IReadOnlyList<ProductoParaVenta>>> ObtenerParaVentaAsync(
        IReadOnlyCollection<string> productoIds,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var ids = Uri.EscapeDataString(string.Join(',', productoIds));
            using var respuesta = await http.GetAsync(
                $"api/productos/para-venta?ids={ids}",
                cancellationToken);
            if (respuesta.IsSuccessStatusCode)
            {
                var productos = await RespuestaDependencia.LeerAsync<List<ProductoParaVenta>>(
                    respuesta,
                    cancellationToken);
                return productos is null
                    ? Result<IReadOnlyList<ProductoParaVenta>>.Fallo(Result.NoDisponible(
                        RespuestaDependencia.MensajeProductosNoDisponible))
                    : Result<IReadOnlyList<ProductoParaVenta>>.Exito(productos);
            }

            if (respuesta.StatusCode == HttpStatusCode.BadRequest)
            {
                return Result<IReadOnlyList<ProductoParaVenta>>.Fallo(Result.Validacion(
                    "Lineas",
                    "Uno o más identificadores de producto no son válidos."));
            }

            return Result<IReadOnlyList<ProductoParaVenta>>.Fallo(
                Result.NoDisponible(RespuestaDependencia.MensajeProductosNoDisponible));
        }
        catch (Exception ex) when (RespuestaDependencia.EsFallaDeServicio(ex, cancellationToken))
        {
            return Result<IReadOnlyList<ProductoParaVenta>>.Fallo(
                Result.NoDisponible(RespuestaDependencia.MensajeProductosNoDisponible));
        }
    }
}
