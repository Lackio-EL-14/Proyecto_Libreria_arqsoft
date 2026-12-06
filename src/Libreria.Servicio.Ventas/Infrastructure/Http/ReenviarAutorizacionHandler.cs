namespace Libreria.Servicio.Ventas.Infrastructure.Http;

/// <summary>Propaga a Clientes y Productos el bearer que Ventas ya validó.</summary>
public sealed class ReenviarAutorizacionHandler(IHttpContextAccessor accessor) : DelegatingHandler
{
    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        var authorization = accessor.HttpContext?.Request.Headers.Authorization.ToString();
        if (!string.IsNullOrWhiteSpace(authorization)
            && System.Net.Http.Headers.AuthenticationHeaderValue.TryParse(authorization, out var value))
        {
            request.Headers.Authorization = value;
        }

        return base.SendAsync(request, cancellationToken);
    }
}
