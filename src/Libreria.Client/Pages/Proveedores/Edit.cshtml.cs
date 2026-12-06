using System.Globalization;
using Libreria.Client.Adapters.Proveedores;
using Libreria.Client.DTOs.Common;
using Libreria.Client.DTOs.Proveedores;
using Libreria.Client.Seguridad;
using Libreria.Client.Services.Auditoria;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Libreria.Client.Pages.Proveedores;

public sealed class EditModel : PageModel
{
    private readonly IProveedoresApi _proveedores;
    private readonly IAuditoriaService _auditoria;
    private readonly IUrlProtector _protector;

    public EditModel(
        IProveedoresApi proveedores,
        IAuditoriaService auditoria,
        IUrlProtector protector)
    {
        _proveedores = proveedores;
        _auditoria = auditoria;
        _protector = protector;
    }

    [BindProperty]
    public ProveedorInput Input { get; set; } = new();

    public AuditoriaRegistroDto? Auditoria { get; private set; }

    public async Task<IActionResult> OnGetAsync(string? id)
    {
        if (TryDecryptId(id) is not int providerId)
        {
            return BadRequest();
        }

        return await LoadProviderForEditAsync(providerId);
    }

    public async Task<IActionResult> OnPostAsync(string? id)
    {
        if (TryDecryptId(id) is not int providerId)
        {
            return BadRequest();
        }

        if (!ModelState.IsValid)
        {
            return await MostrarConErroresAsync(providerId);
        }

        return await SubmitUpdateAsync(providerId);
    }

    private async Task<IActionResult> LoadProviderForEditAsync(int providerId)
    {
        var proveedor = await _proveedores.ObtenerProveedorAsync(providerId);
        if (proveedor is null)
        {
            return NotFound();
        }

        Input = MapInput(proveedor);
        await CargarAuditoriaAsync(proveedor);
        return Page();
    }

    private async Task<IActionResult> SubmitUpdateAsync(int providerId)
    {
        var resultado = await _proveedores.ActualizarProveedorAsync(providerId, Input);
        if (resultado.NoEncontrado)
        {
            return NotFound();
        }

        if (!resultado.Exitoso)
        {
            ModelState.AgregarErrores(resultado.Errores);
            return await MostrarConErroresAsync(providerId);
        }

        TempData["MensajeExito"] = "Proveedor actualizado correctamente.";
        return RedirectToPage("./Index");
    }

    private static ProveedorInput MapInput(ProveedorDetalleDto proveedor) => new()
    {
        Nit = proveedor.Nit,
        RazonSocial = proveedor.RazonSocial,
        Telefono = proveedor.Telefono,
        Correo = proveedor.Correo,
        NombreContacto = proveedor.NombreContacto ?? string.Empty,
        CargoContacto = proveedor.CargoContacto,
        TelefonoContacto = proveedor.TelefonoContacto,
        CorreoContacto = proveedor.CorreoContacto
    };

    private async Task<IActionResult> MostrarConErroresAsync(int providerId)
    {
        var proveedor = await _proveedores.ObtenerProveedorAsync(providerId);
        if (proveedor is not null)
        {
            await CargarAuditoriaAsync(proveedor);
        }

        return Page();
    }

    private async Task CargarAuditoriaAsync(ProveedorDetalleDto proveedor)
    {
        Auditoria = await _auditoria.ObtenerAsync(
            proveedor.UsuarioCreacionId,
            proveedor.FechaCreacion,
            proveedor.UsuarioModificacionId,
            proveedor.FechaModificacion);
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
