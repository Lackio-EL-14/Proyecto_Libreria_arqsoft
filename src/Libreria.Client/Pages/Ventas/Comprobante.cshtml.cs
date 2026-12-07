using Libreria.Client.Adapters.Reportes;
using Libreria.Client.Clients.Common;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Libreria.Client.Pages.Ventas;

public sealed class ComprobanteModel(IReportesApi reportes) : PageModel
{
    public async Task<IActionResult> OnGetAsync(int id, CancellationToken ct)
    {
        if (id <= 0) return BadRequest();
        try
        {
            var archivo = await reportes.ObtenerComprobanteAsync(id, ct);
            if (archivo is null) return NotFound();

            // Sin FileDownloadName: el navegador puede visualizar el PDF en la pestaña.
            return File(archivo.Contenido, "application/pdf");
        }
        catch (ApiClientException error)
        {
            return new ObjectResult(error.Message) { StatusCode = (int)error.StatusCode };
        }
    }
}
