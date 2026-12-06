namespace Libreria.Servicio.Reportes.Infrastructure.Http;

/// <summary>Reenvía el bearer validado que recibió Reportes al microservicio consultado.</summary>
public sealed class ReenviarAutorizacionHandler(IHttpContextAccessor accessor) : DelegatingHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        var authorization = accessor.HttpContext?.Request.Headers.Authorization.ToString();
        if (!string.IsNullOrWhiteSpace(authorization)
            && System.Net.Http.Headers.AuthenticationHeaderValue.TryParse(authorization, out var value))
            request.Headers.Authorization = value;

        return base.SendAsync(request, ct);
    }
}
