using Libreria.Servicio.Ventas.Application.Factories;
using Libreria.Servicio.Ventas.Application.Ports.Secondary;
using Libreria.Servicio.Ventas.Tests.Fakes;
using Libreria.Servicio.Ventas.Tests.Seguridad;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Libreria.Servicio.Ventas.Tests.Api;

/// <summary>
/// MS Ventas real (Program.cs, seguridad JWT, manejo de errores) con las claves de Keycloak
/// reemplazadas por una clave local. Como el esqueleto todavía no tiene controladores de negocio,
/// se agrega <see cref="ControladorDePrueba"/> para comprobar las políticas.
/// </summary>
public sealed class VentasApiFactory : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");

        // Program.cs exige la cadena al arrancar; ninguna prueba abre la conexión.
        builder.UseSetting(
            "ConnectionStrings:VentasDb",
            "Server=127.0.0.1,1;Database=LibreriaVentasPruebas;TrustServerCertificate=True;");

        // Las pruebas de la API no se conectan a RabbitMQ (las de mensajería tienen las suyas).
        builder.UseSetting("RabbitMQ:ConsumidorHabilitado", "false");
        builder.UseSetting("RabbitMQ:PublicadorOutboxHabilitado", "false");

        builder.ConfigureTestServices(servicios =>
        {
            servicios.UsarJwtDePrueba();
            servicios.RemoveAll<VentaRepositoryFactory>();
            servicios.RemoveAll<IUnidadDeTrabajo>();
            servicios.RemoveAll<IOutbox>();
            servicios.RemoveAll<IClientesPort>();
            servicios.RemoveAll<IProductosPort>();
            servicios.AddSingleton<VentaRepositoryFalso>();
            servicios.AddSingleton<UnidadDeTrabajoDirecta>();
            servicios.AddSingleton<IUnidadDeTrabajo>(sp =>
                sp.GetRequiredService<UnidadDeTrabajoDirecta>());
            servicios.AddSingleton<OutboxEnMemoria>();
            servicios.AddSingleton<IOutbox>(sp => sp.GetRequiredService<OutboxEnMemoria>());
            servicios.AddSingleton<ClientesPortFalso>();
            servicios.AddSingleton<IClientesPort>(sp => sp.GetRequiredService<ClientesPortFalso>());
            servicios.AddSingleton<ProductosPortFalso>();
            servicios.AddSingleton<IProductosPort>(sp => sp.GetRequiredService<ProductosPortFalso>());
            servicios.AddSingleton<VentaRepositoryFactory>(sp =>
                new VentaRepositoryFactoryFalsa(sp.GetRequiredService<VentaRepositoryFalso>()));
            servicios.AddControllers().AddApplicationPart(typeof(ControladorDePrueba).Assembly);
        });
    }
}
