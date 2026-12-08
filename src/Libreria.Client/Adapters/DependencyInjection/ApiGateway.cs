using System.Net.Http.Headers;
using Libreria.Client.Adapters.Clientes;
using Libreria.Client.Adapters.Productos;
using Libreria.Client.Adapters.Proveedores;
using Libreria.Client.Adapters.Reportes;
using Libreria.Client.Adapters.Usuarios;
using Libreria.Client.Adapters.Ventas;
using Libreria.Client.Clients.Common;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Libreria.Client.Adapters.DependencyInjection;

public static class ApiGateway
{
    public const string NombreCliente = "ApiGateway";
    public const string BaseUrlClave = "Servicios:Gateway:BaseUrl";
    public const string TimeoutClave = "Servicios:TimeoutSeconds";

    public static IServiceCollection AddContextoUsuarioServicios(this IServiceCollection services)
    {
        services.AddHttpContextAccessor();
        services.TryAddSingleton(TimeProvider.System);
        services.AddTransient<BearerTokenDelegatingHandler>();
        return services;
    }

    public static IServiceCollection AddApiGateway(this IServiceCollection services, IConfiguration configuration)
    {
        var baseAddress = ReadGatewayUrl(configuration);

        services
            .AddHttpClient(NombreCliente, client =>
            {
                client.BaseAddress = baseAddress;
                client.Timeout = Timeout.InfiniteTimeSpan;
                client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            })
            .AddHttpMessageHandler<BearerTokenDelegatingHandler>()
            .AddResilienciaHttp(configuration);

        return services;
    }

    public static IServiceCollection AddModuloClientes(this IServiceCollection services) =>
        services.AddScoped<IClientesApi, ClientesApiAdapter>();

    public static IServiceCollection AddModuloProveedores(this IServiceCollection services) =>
        services.AddScoped<IProveedoresApi, ProveedoresApiAdapter>();

    public static IServiceCollection AddModuloProductos(this IServiceCollection services) =>
        services.AddScoped<IProductosApi, ProductosApiAdapter>();

    public static IServiceCollection AddModuloUsuarios(this IServiceCollection services) =>
        services.AddScoped<IUsuariosApi, UsuariosApiAdapter>();

    public static IServiceCollection AddModuloVentas(this IServiceCollection services) =>
        services.AddScoped<IVentasApi, VentasApiAdapter>();

    public static IServiceCollection AddModuloReportes(this IServiceCollection services) =>
        services.AddScoped<IReportesApi, ReportesApiAdapter>();

    private static Uri ReadGatewayUrl(IConfiguration configuration)
    {
        var baseUrl = configuration[BaseUrlClave];
        if (!Uri.TryCreate(baseUrl, UriKind.Absolute, out var baseAddress))
        {
            throw new InvalidOperationException($"Falta configurar {BaseUrlClave} con una URL absoluta.");
        }

        return new Uri(baseAddress.AbsoluteUri.TrimEnd('/') + "/");
    }
}
