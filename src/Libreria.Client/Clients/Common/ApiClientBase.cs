using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Libreria.Client.DTOs.Common;
using Polly;

namespace Libreria.Client.Clients.Common;

public abstract class ApiClientBase : IApiClient
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly HttpClient _httpClient;
    private readonly string _servicio;

    protected ApiClientBase(HttpClient httpClient, string servicio)
    {
        _httpClient = httpClient;
        _servicio = servicio;
    }

    protected async Task<T?> LeerAsync<T>(string url, CancellationToken ct) where T : class
    {
        using var respuesta = await SendCoreAsync(new HttpRequestMessage(HttpMethod.Get, url), ct);
        await EnsureSuccessAsync(respuesta, ct);
        return await respuesta.Content.ReadFromJsonAsync<T>(cancellationToken: ct);
    }

    protected async Task<T?> LeerOpcionalAsync<T>(string url, CancellationToken ct) where T : class
    {
        using var respuesta = await SendCoreAsync(new HttpRequestMessage(HttpMethod.Get, url), ct);
        if (respuesta.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        await EnsureSuccessAsync(respuesta, ct);
        return await respuesta.Content.ReadFromJsonAsync<T>(cancellationToken: ct);
    }

    protected async Task<ArchivoApi?> LeerArchivoAsync(string url, string nombrePorDefecto, CancellationToken ct)
    {
        using var respuesta = await SendCoreAsync(new HttpRequestMessage(HttpMethod.Get, url), ct);
        if (respuesta.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        await EnsureSuccessAsync(respuesta, ct);
        return await ReadFilePayloadAsync(respuesta, nombrePorDefecto, ct);
    }

    protected Task<ResultadoApi> EnviarPostAsync<TCuerpo>(string url, TCuerpo cuerpo, CancellationToken ct) =>
        EnviarAsync(() => _httpClient.PostAsJsonAsync(url, cuerpo, ct), ct);

    protected async Task<(ResultadoApi Resultado, TRespuesta? Valor)> EnviarPostConRespuestaAsync<TCuerpo, TRespuesta>(
        string url,
        TCuerpo cuerpo,
        CancellationToken ct)
        where TRespuesta : class
    {
        try
        {
            using var respuesta = await _httpClient.PostAsJsonAsync(url, cuerpo, ct);
            return await ParsePostResponseAsync<TRespuesta>(respuesta, ct);
        }
        catch (JsonException)
        {
            return (ResultadoApi.Invalido($"El servicio de {_servicio} no devolvió la respuesta esperada."), null);
        }
        catch (Exception error) when (IsUnavailableException(error, ct))
        {
            return (ResultadoApi.Invalido(ResultadoApiTraductor.MensajeNoDisponible(_servicio)), null);
        }
    }

    protected Task<ResultadoApi> EnviarPutAsync<TCuerpo>(string url, TCuerpo cuerpo, CancellationToken ct) =>
        EnviarAsync(() => _httpClient.PutAsJsonAsync(url, cuerpo, ct), ct);

    protected Task<ResultadoApi> EnviarPatchAsync(string url, CancellationToken ct) =>
        EnviarAsync(() => _httpClient.PatchAsync(url, null, ct), ct);

    protected Task<ResultadoApi> EnviarPatchAsync<TCuerpo>(string url, TCuerpo cuerpo, CancellationToken ct) =>
        EnviarAsync(() => _httpClient.PatchAsJsonAsync(url, cuerpo, ct), ct);

    public Task<TResponse?> GetAsync<TResponse>(string requestUri, CancellationToken cancellationToken = default) =>
        SendAsync<TResponse>(new HttpRequestMessage(HttpMethod.Get, requestUri), cancellationToken);

    public Task<TResponse?> PostAsync<TRequest, TResponse>(string requestUri, TRequest request, CancellationToken cancellationToken = default) =>
        SendAsync<TResponse>(CreateJsonRequest(HttpMethod.Post, requestUri, request), cancellationToken);

    public Task PostAsync<TRequest>(string requestUri, TRequest request, CancellationToken cancellationToken = default) =>
        SendAsync(CreateJsonRequest(HttpMethod.Post, requestUri, request), cancellationToken);

    public Task<TResponse?> PutAsync<TRequest, TResponse>(string requestUri, TRequest request, CancellationToken cancellationToken = default) =>
        SendAsync<TResponse>(CreateJsonRequest(HttpMethod.Put, requestUri, request), cancellationToken);

    public Task PutAsync<TRequest>(string requestUri, TRequest request, CancellationToken cancellationToken = default) =>
        SendAsync(CreateJsonRequest(HttpMethod.Put, requestUri, request), cancellationToken);

    public Task DeleteAsync(string requestUri, CancellationToken cancellationToken = default) =>
        SendAsync(new HttpRequestMessage(HttpMethod.Delete, requestUri), cancellationToken);

    private async Task<ResultadoApi> EnviarAsync(Func<Task<HttpResponseMessage>> peticion, CancellationToken ct)
    {
        try
        {
            using var respuesta = await peticion();
            return await ResultadoApiTraductor.ConvertirAsync(respuesta, _servicio, ct);
        }
        catch (Exception error) when (IsUnavailableException(error, ct))
        {
            return ResultadoApi.Invalido(ResultadoApiTraductor.MensajeNoDisponible(_servicio));
        }
    }

    private async Task<(ResultadoApi Resultado, TRespuesta? Valor)> ParsePostResponseAsync<TRespuesta>(
        HttpResponseMessage respuesta,
        CancellationToken ct)
        where TRespuesta : class
    {
        var resultado = await ResultadoApiTraductor.ConvertirAsync(respuesta, _servicio, ct);
        if (!resultado.Exitoso)
        {
            return (resultado, null);
        }

        var valor = await respuesta.Content.ReadFromJsonAsync<TRespuesta>(JsonOptions, ct);
        return valor is null
            ? (ResultadoApi.Invalido($"El servicio de {_servicio} no devolvió la respuesta esperada."), null)
            : (resultado, valor);
    }

    private static async Task<ArchivoApi> ReadFilePayloadAsync(
        HttpResponseMessage respuesta,
        string nombrePorDefecto,
        CancellationToken ct)
    {
        var contenido = await respuesta.Content.ReadAsByteArrayAsync(ct);
        var cabecera = respuesta.Content.Headers.ContentDisposition;
        var nombre = (cabecera?.FileNameStar ?? cabecera?.FileName)?.Trim('"');
        var tipo = respuesta.Content.Headers.ContentType?.MediaType ?? "application/octet-stream";

        return new ArchivoApi(contenido, string.IsNullOrWhiteSpace(nombre) ? nombrePorDefecto : nombre, tipo);
    }

    private static HttpRequestMessage CreateJsonRequest<TRequest>(HttpMethod method, string requestUri, TRequest request) =>
        new(method, requestUri) { Content = JsonContent.Create(request, options: JsonOptions) };

    private async Task<TResponse?> SendAsync<TResponse>(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        using var response = await SendCoreAsync(request, cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);

        if (response.Content.Headers.ContentLength == 0)
        {
            return default;
        }

        return await response.Content.ReadFromJsonAsync<TResponse>(JsonOptions, cancellationToken);
    }

    private async Task SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        using var response = await SendCoreAsync(request, cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);
    }

    private async Task<HttpResponseMessage> SendCoreAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        try
        {
            return await _httpClient.SendAsync(request, cancellationToken);
        }
        catch (Exception exception) when (IsUnavailableException(exception, cancellationToken))
        {
            throw new ServicioNoDisponibleException(_servicio, exception);
        }
    }

    private static bool IsUnavailableException(Exception error, CancellationToken ct) =>
        IsTransportOrResilienceFailure(error) || IsTimeoutCancellation(error, ct);

    private static bool IsTransportOrResilienceFailure(Exception error) =>
        error is HttpRequestException or ExecutionRejectedException;

    private static bool IsTimeoutCancellation(Exception error, CancellationToken ct) =>
        error is OperationCanceledException && !ct.IsCancellationRequested;

    private async Task EnsureSuccessAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        if (response.IsSuccessStatusCode)
        {
            return;
        }

        if (EsServicioNoDisponible(response.StatusCode))
        {
            throw CrearServicioNoDisponible(response.StatusCode);
        }

        var problem = await TryReadProblemAsync(response, cancellationToken);
        throw new ApiClientException(
            _servicio,
            response.StatusCode,
            ResolveErrorMessage(response.StatusCode, problem),
            problem?.Errors);
    }

    private static async Task<ApiProblemDetailsDto?> TryReadProblemAsync(
        HttpResponseMessage response,
        CancellationToken cancellationToken)
    {
        try
        {
            return await response.Content.ReadFromJsonAsync<ApiProblemDetailsDto>(JsonOptions, cancellationToken);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private string ResolveErrorMessage(HttpStatusCode statusCode, ApiProblemDetailsDto? problem) =>
        statusCode == HttpStatusCode.Forbidden
            ? ResultadoApiTraductor.MensajeSinPermiso
            : problem?.Detail ?? problem?.Title ?? $"El servicio de {_servicio} rechazó la solicitud.";

    private ServicioNoDisponibleException CrearServicioNoDisponible(HttpStatusCode statusCode) =>
        new(_servicio, new HttpRequestException($"El gateway respondió {(int)statusCode}.", null, statusCode));

    private static bool EsServicioNoDisponible(HttpStatusCode statusCode) =>
        statusCode is HttpStatusCode.BadGateway
            or HttpStatusCode.ServiceUnavailable
            or HttpStatusCode.GatewayTimeout;
}
