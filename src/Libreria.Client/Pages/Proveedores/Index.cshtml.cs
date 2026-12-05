using System.Globalization;
using Libreria.Client.Adapters.Proveedores;
using Libreria.Client.DTOs.Proveedores;
using Libreria.Client.Seguridad;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Libreria.Client.Pages.Proveedores;

public sealed class IndexModel : PageModel
{
    private readonly IProveedoresApi _proveedores;
    private readonly IUrlProtector _protector;

    public IndexModel(IProveedoresApi proveedores, IUrlProtector protector)
    {
        _proveedores = proveedores;
        _protector = protector;
    }

    [BindProperty(SupportsGet = true)]
    public string? Busqueda { get; set; }

    [BindProperty(SupportsGet = true)]
    public EstadoFiltroProveedores Estado { get; set; } = EstadoFiltroProveedores.Activos;

    [BindProperty(SupportsGet = true)]
    public OrdenProveedores Orden { get; set; } = OrdenProveedores.RazonSocial;

    [BindProperty(SupportsGet = true)]
    public bool Descendente { get; set; }

    public IReadOnlyList<ProveedorDetalleDto> Proveedores { get; private set; } = [];

    public bool HayFiltros =>
        !string.IsNullOrWhiteSpace(Busqueda)
        || Estado != EstadoFiltroProveedores.Activos;

    public string ProtegerId(int id) =>
        _protector.Cifrar(id.ToString(CultureInfo.InvariantCulture));

    public async Task OnGetAsync()
    {
        Busqueda = Busqueda?.Trim();
        Proveedores = await _proveedores.ObtenerProveedoresAsync(
            new FiltroProveedores(Busqueda, Estado, Orden, Descendente));
    }

    public Task<IActionResult> OnPostDarDeBajaAsync(string? id) =>
        ChangeStatusFromProtectedIdAsync(id, false, "Proveedor dado de baja correctamente.");

    public Task<IActionResult> OnPostReactivarAsync(string? id) =>
        ChangeStatusFromProtectedIdAsync(id, true, "Proveedor reactivado correctamente.");

    public Dictionary<string, string?> RutaOrden(OrdenProveedores columna) => new()
    {
        ["busqueda"] = Busqueda,
        ["estado"] = Estado.ToString(),
        ["orden"] = columna.ToString(),
        ["descendente"] = (columna == Orden && !Descendente).ToString().ToLowerInvariant()
    };

    public string AriaSort(OrdenProveedores columna) =>
        columna != Orden ? "none" : Descendente ? "descending" : "ascending";

    public string IndicadorOrden(OrdenProveedores columna) =>
        columna != Orden ? string.Empty : Descendente ? "▼" : "▲";

    private async Task<IActionResult> ChangeStatusFromProtectedIdAsync(
        string? protectedId,
        bool activo,
        string mensajeExito)
    {
        if (TryDecryptId(protectedId) is not int providerId)
        {
            return BadRequest();
        }

        return await ChangeStatusAsync(providerId, activo, mensajeExito);
    }

    private async Task<IActionResult> ChangeStatusAsync(
        int providerId,
        bool activo,
        string mensajeExito)
    {
        var resultado = await _proveedores.CambiarEstadoProveedorAsync(providerId, activo);
        if (resultado.Exitoso)
        {
            TempData["MensajeExito"] = mensajeExito;
        }
        else
        {
            TempData["MensajeError"] = resultado.Errores.Values.FirstOrDefault()
                ?? "No se pudo cambiar el estado del proveedor.";
        }

        return RedirectToPage("./Index");
    }

    private int? TryDecryptId(string? protectedId)
    {
        if (string.IsNullOrWhiteSpace(protectedId))
        {
            return null;
        }

        return ParsePositiveInt(_protector.Descifrar(protectedId));
    }

    private static int? ParsePositiveInt(string? decrypted) =>
        int.TryParse(decrypted, NumberStyles.None, CultureInfo.InvariantCulture, out var id) && id > 0
            ? id
            : null;
}
