using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Libreria.Servicio.Reportes.Application.Abstractions;
using Libreria.Servicio.Reportes.Domain;
using Libreria.Servicio.Reportes.Domain.Reportes;

namespace Libreria.Servicio.Reportes.Infrastructure.Http;

internal static class RespuestaDependencia
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static async Task<Result<T>> LeerAsync<T>(HttpResponseMessage respuesta, CancellationToken ct)
    {
        if (respuesta.IsSuccessStatusCode)
        {
            var valor = await respuesta.Content.ReadFromJsonAsync<T>(Json, ct);
            return valor is null
                ? Result<T>.Error("El servicio respondió sin datos válidos.")
                : Result<T>.Success(valor);
        }

        return respuesta.StatusCode switch
        {
            HttpStatusCode.NotFound => Result<T>.Fallo(Result.NoEncontrado("No se encontró la venta solicitada.")),
            HttpStatusCode.Conflict => Result<T>.Fallo(Result.Conflicto(string.Empty, "La venta no está disponible para el reporte.")),
            _ when (int)respuesta.StatusCode >= 500 => Result<T>.Fallo(Result.NoDisponible(MensajeNoDisponible)),
            _ => Result<T>.Error("No se pudieron consultar los datos necesarios para el reporte.")
        };
    }

    public const string MensajeNoDisponible = "Un servicio necesario para el reporte no está disponible. Intente nuevamente.";
}

public sealed class VentasReportesHttpAdapter(HttpClient http) : IVentasReportesApi
{
    public async Task<Result<ComprobanteReporte>> ObtenerComprobanteAsync(int ventaId, CancellationToken ct)
    {
        try
        {
            using var respuesta = await http.GetAsync($"api/ventas/{ventaId}/comprobante-datos", ct);
            return await RespuestaDependencia.LeerAsync<ComprobanteReporte>(respuesta, ct);
        }
        catch (Exception ex) when (EsFallaDeServicio(ex, ct))
        {
            return Result<ComprobanteReporte>.Fallo(Result.NoDisponible(RespuestaDependencia.MensajeNoDisponible));
        }
    }

    public async Task<Result<VentaDetalleReporte>> ObtenerDetalleAsync(int ventaId, CancellationToken ct)
    {
        try
        {
            using var respuesta = await http.GetAsync($"api/ventas/{ventaId}", ct);
            return await RespuestaDependencia.LeerAsync<VentaDetalleReporte>(respuesta, ct);
        }
        catch (Exception ex) when (EsFallaDeServicio(ex, ct))
        {
            return Result<VentaDetalleReporte>.Fallo(Result.NoDisponible(RespuestaDependencia.MensajeNoDisponible));
        }
    }

    public async Task<Result<IReadOnlyList<VentaReporte>>> ListarAsync(
        DateOnly? desde, DateOnly? hasta, CancellationToken ct)
    {
        try
        {
            var query = new List<string> { "orden=Fecha", "descendente=true" };
            if (desde.HasValue) query.Add($"desde={desde:yyyy-MM-dd}");
            if (hasta.HasValue) query.Add($"hasta={hasta:yyyy-MM-dd}");
            using var respuesta = await http.GetAsync($"api/ventas?{string.Join('&', query)}", ct);
            return await RespuestaDependencia.LeerAsync<IReadOnlyList<VentaReporte>>(respuesta, ct);
        }
        catch (Exception ex) when (EsFallaDeServicio(ex, ct))
        {
            return Result<IReadOnlyList<VentaReporte>>.Fallo(Result.NoDisponible(RespuestaDependencia.MensajeNoDisponible));
        }
    }

    internal static bool EsFallaDeServicio(Exception ex, CancellationToken ct) =>
        ex is HttpRequestException or Polly.Timeout.TimeoutRejectedException or Polly.CircuitBreaker.BrokenCircuitException
        || ex is TaskCanceledException && !ct.IsCancellationRequested;
}

public sealed class ClientesReportesHttpAdapter(HttpClient http) : IClientesReportesApi
{
    public async Task<Result<IReadOnlyList<ClienteReporte>>> ListarAsync(CancellationToken ct)
    {
        try
        {
            using var respuesta = await http.GetAsync("api/clientes?orden=RazonSocial&descendente=false", ct);
            return await RespuestaDependencia.LeerAsync<IReadOnlyList<ClienteReporte>>(respuesta, ct);
        }
        catch (Exception ex) when (VentasReportesHttpAdapter.EsFallaDeServicio(ex, ct))
        {
            return Result<IReadOnlyList<ClienteReporte>>.Fallo(Result.NoDisponible(RespuestaDependencia.MensajeNoDisponible));
        }
    }
}

public sealed class ProductosReportesHttpAdapter(HttpClient http) : IProductosReportesApi
{
    private sealed record ListadoProductos(IReadOnlyList<ProductoReporte>? Productos);

    public async Task<Result<IReadOnlyList<ProductoReporte>>> ListarAsync(CancellationToken ct)
    {
        try
        {
            // Productos responde { "productos": [...], "categorias": [...], "marcas": [...] } (listado del CRUD).
            using var respuesta = await http.GetAsync("api/productos?orden=nombre", ct);
            var listado = await RespuestaDependencia.LeerAsync<ListadoProductos>(respuesta, ct);
            return listado.IsError
                ? Result<IReadOnlyList<ProductoReporte>>.Fallo(listado)
                : Result<IReadOnlyList<ProductoReporte>>.Success(listado.Valor.Productos ?? []);
        }
        catch (Exception ex) when (VentasReportesHttpAdapter.EsFallaDeServicio(ex, ct))
        {
            return Result<IReadOnlyList<ProductoReporte>>.Fallo(Result.NoDisponible(RespuestaDependencia.MensajeNoDisponible));
        }
    }
}
