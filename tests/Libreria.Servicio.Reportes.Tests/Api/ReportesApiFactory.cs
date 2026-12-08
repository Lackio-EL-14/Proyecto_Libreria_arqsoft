using Libreria.Servicio.Reportes.Tests.Seguridad;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Libreria.Servicio.Reportes.Application.Abstractions;
using Libreria.Servicio.Reportes.Domain.Reportes;
using Libreria.Servicio.Reportes.Domain;
using Libreria.Servicio.Reportes.Infrastructure.Export;

namespace Libreria.Servicio.Reportes.Tests.Api;

/// <summary>
/// MS Reportes real (Program.cs, seguridad JWT, manejo de errores) con las claves de Keycloak
/// reemplazadas por una clave local. Como el esqueleto todavía no tiene controladores de negocio,
/// se agrega <see cref="ControladorDePrueba"/> para comprobar las políticas.
/// </summary>
public sealed class ReportesApiFactory : WebApplicationFactory<Program>
{
    private readonly IVentasReportesApi _ventasApi;

    public CapturarGeneradorPdf Pdf { get; } = new();

    public ReportesApiFactory(IVentasReportesApi? ventasApi = null)
    {
        _ventasApi = ventasApi ?? new VentasReportesApiFalsa();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.ConfigureLogging(logging => logging.ClearProviders());

        builder.ConfigureTestServices(servicios =>
        {
            servicios.AddDataProtection().UseEphemeralDataProtectionProvider();
            servicios.UsarJwtDePrueba();
            servicios.AddControllers().AddApplicationPart(typeof(ControladorDePrueba).Assembly);
            servicios.RemoveAll<IVentasReportesApi>();
            servicios.AddSingleton(_ventasApi);
            servicios.RemoveAll<IReportePdfGenerator>();
            servicios.AddSingleton<IReportePdfGenerator>(Pdf);
        });
    }
}

public sealed class CapturarGeneradorPdf : IReportePdfGenerator
{
    private readonly ReportePdfGenerator _real = new();
    public DocumentoReporte? UltimoDocumento { get; private set; }

    public byte[] Generar(DocumentoReporte documento, byte[]? grafico = null)
    {
        UltimoDocumento = documento;
        return _real.Generar(documento, grafico);
    }
}

public sealed class VentasReportesApiFalsa : IVentasReportesApi
{
    public Result<ComprobanteReporte> Resultado { get; set; } = Result<ComprobanteReporte>.Success(
        new ComprobanteReporte(
            42, new DateTime(2026, 12, 6, 10, 30, 0), "1234567", "Cliente Prueba",
            "MP", "Completada", 125.50m,
            [new LineaComprobanteReporte(2, "Libro de prueba", 62.75m, 125.50m)]));

    public Task<Result<ComprobanteReporte>> ObtenerComprobanteAsync(int ventaId, CancellationToken ct) =>
        Task.FromResult(Resultado);

    public Task<Result<VentaDetalleReporte>> ObtenerDetalleAsync(int ventaId, CancellationToken ct) =>
        Task.FromResult(Result<VentaDetalleReporte>.Error("No usado."));

    public Task<Result<IReadOnlyList<VentaReporte>>> ListarAsync(DateOnly? desde, DateOnly? hasta, CancellationToken ct) =>
        Task.FromResult(Result<IReadOnlyList<VentaReporte>>.Success([]));
}
