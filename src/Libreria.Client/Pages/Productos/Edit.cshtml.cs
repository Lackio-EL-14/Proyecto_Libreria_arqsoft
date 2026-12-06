using Libreria.Client.Adapters.Productos;
using Libreria.Client.DTOs.Common;
using Libreria.Client.DTOs.Productos;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Libreria.Client.Pages.Productos;

public class EditModel : PageModel, IProductoFormulario
{
    private readonly IProductosApi _productos;

    public EditModel(IProductosApi productos)
    {
        _productos = productos;
    }

    public string Id { get; private set; } = string.Empty;

    [BindProperty]
    public ProductoInput Input { get; set; } = new();

    public IReadOnlyList<CategoriaOptionDto> Categorias { get; private set; } = [];
    public IReadOnlyList<MarcaOptionDto> Marcas { get; private set; } = [];

    public async Task<IActionResult> OnGetAsync(string id)
    {
        if (string.IsNullOrWhiteSpace(id) || id.Length != 24 || !id.All(Uri.IsHexDigit))
        {
            return BadRequest("El identificador del producto no es válido.");
        }

        var edicion = await _productos.ObtenerProductoParaEdicionAsync(id);
        if (edicion is null)
        {
            return NotFound();
        }

        Id = id;
        Input = edicion.Input;
        Categorias = edicion.Categorias;
        Marcas = edicion.Marcas;

        return Page();
    }

    public async Task<IActionResult> OnPostAsync(string id)
    {
        if (string.IsNullOrWhiteSpace(id) || id.Length != 24 || !id.All(Uri.IsHexDigit))
        {
            return BadRequest("El identificador del producto no es válido.");
        }

        // Ver Create: los mensajes del formulario primero; después, el Result del MS.
        if (!ModelState.IsValid)
        {
            Id = id;
            await CargarOpcionesAsync(id);
            return Page();
        }

        var resultado = await _productos.ActualizarProductoAsync(id, Input);
        if (resultado.NoEncontrado)
        {
            return NotFound();
        }

        if (!resultado.Exitoso)
        {
            AgregarErrores(resultado.Errores);
            Id = id;
            await CargarOpcionesAsync(id);
            return Page();
        }

        TempData["MensajeExito"] = "Producto actualizado correctamente.";

        return RedirectToPage("Details", new { id });
    }

    private async Task CargarOpcionesAsync(string id)
    {
        var edicion = await _productos.ObtenerProductoParaEdicionAsync(id);
        if (edicion is null)
        {
            return;
        }

        Categorias = edicion.Categorias;
        Marcas = edicion.Marcas;
    }

    private void AgregarErrores(IReadOnlyDictionary<string, string> errores)
    {
        foreach (var error in errores)
        {
            ModelState.AddModelError(error.Key, error.Value);
        }
    }
}
