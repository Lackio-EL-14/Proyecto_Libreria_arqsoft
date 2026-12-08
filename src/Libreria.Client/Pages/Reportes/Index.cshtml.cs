using Libreria.Client.Adapters.Reportes;
using Libreria.Client.Clients.Common;
using Libreria.Client.DTOs.Reportes;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Libreria.Client.Pages.Reportes;

public sealed class IndexModel(IReportesApi reportes) : PageModel
{
    [BindProperty] public DateOnly? DesdeCliente { get; set; }
    [BindProperty] public DateOnly? HastaCliente { get; set; }
    [BindProperty] public OrdenVentasPorCliente Orden { get; set; } = OrdenVentasPorCliente.Monto;
    [BindProperty] public bool Descendente { get; set; } = true;
    [BindProperty] public DateOnly? DesdeCategoria { get; set; }
    [BindProperty] public DateOnly? HastaCategoria { get; set; }
    public string? MensajeError { get; private set; }

    /// <summary>Al abrir la página, los dos reportes proponen los últimos 30 días (hora de Bolivia).</summary>
    public void OnGet()
    {
        var hoy = DateOnly.FromDateTime(Formato.FechaLocal.ABolivia(DateTime.UtcNow));
        DesdeCliente = DesdeCategoria = hoy.AddDays(-30);
        HastaCliente = HastaCategoria = hoy;
    }

    public async Task<IActionResult> OnPostVentasPorClienteAsync(CancellationToken ct)
    {
        if (!RangoValido(DesdeCliente, HastaCliente, out var mensaje)) return MostrarError(mensaje);
        try
        {
            var archivo = await reportes.ObtenerVentasPorClienteAsync(
                new(DesdeCliente!.Value, HastaCliente!.Value, Orden, Descendente), ct);
            return archivo is null ? MostrarError("No se generó el reporte.") : File(archivo.Contenido, archivo.TipoContenido, archivo.NombreArchivo);
        }
        catch (Exception error) when (error is ServicioNoDisponibleException or ApiClientException)
        {
            return MostrarError(error.Message);
        }
    }

    public async Task<IActionResult> OnPostVentasPorCategoriaAsync(CancellationToken ct)
    {
        if (!RangoValido(DesdeCategoria, HastaCategoria, out var mensaje)) return MostrarError(mensaje);
        try
        {
            var archivo = await reportes.ObtenerVentasPorCategoriaAsync(
                new(DesdeCategoria!.Value, HastaCategoria!.Value), ct);
            return archivo is null ? MostrarError("No se generó el reporte.") : File(archivo.Contenido, archivo.TipoContenido, archivo.NombreArchivo);
        }
        catch (Exception error) when (error is ServicioNoDisponibleException or ApiClientException)
        {
            return MostrarError(error.Message);
        }
    }

    private PageResult MostrarError(string mensaje)
    {
        MensajeError = mensaje;
        return Page();
    }

    private static bool RangoValido(DateOnly? desde, DateOnly? hasta, out string mensaje)
    {
        mensaje = desde is null || hasta is null
            ? "Seleccione ambas fechas."
            : hasta < desde ? "La fecha hasta debe ser igual o posterior a desde." : string.Empty;
        return mensaje.Length == 0;
    }
}
