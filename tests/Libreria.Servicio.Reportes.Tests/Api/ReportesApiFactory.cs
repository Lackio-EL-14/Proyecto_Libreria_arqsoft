using Libreria.Servicio.Reportes.Tests.Seguridad;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Libreria.Servicio.Reportes.Tests.Api;

/// <summary>
/// MS Reportes real (Program.cs, seguridad JWT, manejo de errores) con las claves de Keycloak
/// reemplazadas por una clave local. Como el esqueleto todavía no tiene controladores de negocio,
/// se agrega <see cref="ControladorDePrueba"/> para comprobar las políticas.
/// </summary>
public sealed class ReportesApiFactory : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.ConfigureLogging(logging => logging.ClearProviders());

        builder.ConfigureTestServices(servicios =>
        {
            servicios.AddDataProtection().UseEphemeralDataProtectionProvider();
            servicios.UsarJwtDePrueba();
            servicios.AddControllers().AddApplicationPart(typeof(ControladorDePrueba).Assembly);
        });
    }
}
