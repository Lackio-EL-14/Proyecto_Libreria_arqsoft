using System.Globalization;
using Libreria.Client.Adapters.Clientes;
using Libreria.Client.DTOs.Clientes;
using Libreria.Client.DTOs.Usuarios;
using Libreria.Client.Seguridad;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Libreria.Client.Pages.Clientes;

public class IndexModel : PageModel
{
    private readonly IClientesApi _clientes;
    private readonly IUrlProtector _protector;

    public IndexModel(IClientesApi clientes, IUrlProtector protector)
    {
        _clientes = clientes;
        _protector = protector;
    }

    [BindProperty(SupportsGet = true)]
    public string? Busqueda { get; set; }

    [BindProperty(SupportsGet = true)]
    public EstadoFiltroClientes Estado { get; set; } = EstadoFiltroClientes.Activos;

    [BindProperty(SupportsGet = true)]
    public OrdenClientes Orden { get; set; } = OrdenClientes.RazonSocial;

    [BindProperty(SupportsGet = true)]
    public bool Descendente { get; set; }

    public IReadOnlyList<ClienteDetalleDto> Clientes { get; private set; } = [];

    public bool PuedeCambiarEstado => User.IsInRole(RolesSistema.Administrador);

    public bool HayFiltros => !string.IsNullOrWhiteSpace(Busqueda) || Estado != EstadoFiltroClientes.Activos;

    public string ProtegerId(int id) =>
        _protector.Cifrar(id.ToString(CultureInfo.InvariantCulture));

    public async Task OnGetAsync()
    {
        Busqueda = Busqueda?.Trim();
        Clientes = await _clientes.ObtenerClientesAsync(
            new FiltroClientes(Busqueda, Estado, Orden, Descendente));
    }

    public Task<IActionResult> OnPostDarDeBajaAsync(string? id) =>
        ChangeStatusFromProtectedIdAsync(id, activo: false, "Cliente dado de baja correctamente.");

    public Task<IActionResult> OnPostReactivarAsync(string? id) =>
        ChangeStatusFromProtectedIdAsync(id, activo: true, "Cliente reactivado correctamente.");

    public Dictionary<string, string?> RutaOrden(OrdenClientes columna) => new()
    {
        ["busqueda"] = Busqueda,
        ["estado"] = Estado.ToString(),
        ["orden"] = columna.ToString(),
        ["descendente"] = (columna == Orden && !Descendente).ToString().ToLowerInvariant()
    };

    public string AriaSort(OrdenClientes columna) =>
        columna != Orden ? "none" : Descendente ? "descending" : "ascending";

    public string IndicadorOrden(OrdenClientes columna) =>
        columna != Orden ? string.Empty : Descendente ? "▼" : "▲";

    private async Task<IActionResult> ChangeStatusFromProtectedIdAsync(
        string? protectedId,
        bool activo,
        string mensajeExito)
    {
        if (!PuedeCambiarEstado)
        {
            return Forbid();
        }

        if (TryDecryptId(protectedId) is not int clientId)
        {
            return BadRequest();
        }

        return await ChangeStatusAsync(clientId, activo, mensajeExito);
    }

    private async Task<IActionResult> ChangeStatusAsync(int clientId, bool activo, string mensajeExito)
    {
        var resultado = await _clientes.CambiarEstadoClienteAsync(clientId, activo);
        if (resultado.Exitoso)
        {
            TempData["MensajeExito"] = mensajeExito;
        }
        else
        {
            TempData["MensajeError"] = resultado.Errores.Values.FirstOrDefault()
                ?? "No se pudo cambiar el estado del cliente.";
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
