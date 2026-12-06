using System.Globalization;
using Libreria.Client.Adapters.Clientes;
using Libreria.Client.DTOs.Clientes;
using Libreria.Client.DTOs.Common;
using Libreria.Client.Seguridad;
using Libreria.Client.Services.Auditoria;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Libreria.Client.Pages.Clientes;

public class EditModel : PageModel
{
    private readonly IClientesApi _clientes;
    private readonly IAuditoriaService _auditoria;
    private readonly IUrlProtector _protector;

    public EditModel(IClientesApi clientes, IAuditoriaService auditoria, IUrlProtector protector)
    {
        _clientes = clientes;
        _auditoria = auditoria;
        _protector = protector;
    }

    [BindProperty]
    public ClienteInput Input { get; set; } = new();

    public AuditoriaRegistroDto? Auditoria { get; private set; }

    public async Task<IActionResult> OnGetAsync(string? id)
    {
        if (TryDecryptId(id) is not int clientId)
        {
            return BadRequest();
        }

        return await LoadClientForEditAsync(clientId);
    }

    public async Task<IActionResult> OnPostAsync(string? id)
    {
        if (TryDecryptId(id) is not int clientId)
        {
            return BadRequest();
        }

        if (!ModelState.IsValid)
        {
            return await MostrarConErroresAsync(clientId);
        }

        return await SubmitUpdateAsync(clientId);
    }

    private async Task<IActionResult> LoadClientForEditAsync(int clientId)
    {
        var cliente = await _clientes.ObtenerClienteAsync(clientId);
        if (cliente is null)
        {
            return NotFound();
        }

        Input = new ClienteInput
        {
            CiNit = cliente.CiNit,
            RazonSocial = cliente.RazonSocial,
            Correo = cliente.Correo
        };

        await CargarAuditoriaAsync(cliente);
        return Page();
    }

    private async Task<IActionResult> SubmitUpdateAsync(int clientId)
    {
        var resultado = await _clientes.ActualizarClienteAsync(clientId, Input);
        if (resultado.NoEncontrado)
        {
            return NotFound();
        }

        if (!resultado.Exitoso)
        {
            ModelState.AgregarErrores(resultado.Errores);
            return await MostrarConErroresAsync(clientId);
        }

        TempData["MensajeExito"] = "Cliente actualizado correctamente.";
        return RedirectToPage("./Index");
    }

    private async Task<IActionResult> MostrarConErroresAsync(int clientId)
    {
        var cliente = await _clientes.ObtenerClienteAsync(clientId);
        if (cliente is not null)
        {
            await CargarAuditoriaAsync(cliente);
        }

        return Page();
    }

    private async Task CargarAuditoriaAsync(ClienteDetalleDto cliente)
    {
        Auditoria = await _auditoria.ObtenerAsync(
            cliente.UsuarioCreacionId,
            cliente.FechaCreacion,
            cliente.UsuarioModificacionId,
            cliente.FechaModificacion);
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
