using System.ComponentModel.DataAnnotations;
using Libreria.Client.Binding;
using Microsoft.AspNetCore.Mvc;

namespace Libreria.Client.DTOs.Productos;

// Formulario de alta y edición. Los números y los identificadores son anulables para que un campo vacío
// muestre su mensaje propio y no «The value '' is invalid.» (pruebas del 22/11, C3).
// Los textos coinciden con ProductoValidator del MS Productos, que vuelve a validar todo.
public class ProductoInput
{
    [Display(Name = "Nombre")]
    [Required(ErrorMessage = "El nombre del producto es obligatorio.")]
    public string Nombre { get; set; } = string.Empty;

    [Display(Name = "Descripción específica")]
    public string? DescripcionEspecifica { get; set; }

    [Display(Name = "Es un producto perecedero")]
    public bool EsPerecedero { get; set; }

    [Display(Name = "Fecha de vencimiento")]
    public DateTime? FechaVencimiento { get; set; }

    [Display(Name = "Stock (unidades)")]
    [Required(ErrorMessage = "Ingrese el stock del producto.")]
    [Range(0, int.MaxValue, ErrorMessage = "El stock no puede ser negativo.")]
    public int? Stock { get; set; }

    [Display(Name = "Precio de venta (Bs.)")]
    [Required(ErrorMessage = "Ingrese el precio de venta.")]
    [Range(typeof(decimal), "0", "79228162514264337593543950335",
        ParseLimitsInInvariantCulture = true, ConvertValueInInvariantCulture = true,
        ErrorMessage = "El precio de venta no puede ser negativo.")]
    [ModelBinder(BinderType = typeof(DecimalInvariantModelBinder))]
    public decimal? PrecioVenta { get; set; }

    [Display(Name = "Costo de adquisición (Bs.)")]
    [Required(ErrorMessage = "Ingrese el costo de adquisición.")]
    [Range(typeof(decimal), "0", "79228162514264337593543950335",
        ParseLimitsInInvariantCulture = true, ConvertValueInInvariantCulture = true,
        ErrorMessage = "El costo de adquisición no puede ser negativo.")]
    [ModelBinder(BinderType = typeof(DecimalInvariantModelBinder))]
    public decimal? CostoAdquisicion { get; set; }

    [Display(Name = "Categoría")]
    [Required(ErrorMessage = "Seleccione una categoría.")]
    [RegularExpression("^[0-9a-f]{24}$", ErrorMessage = "Seleccione una categoría válida.")]
    public string? CategoriaId { get; set; }

    [Display(Name = "Marca")]
    [Required(ErrorMessage = "Seleccione una marca.")]
    [RegularExpression("^[0-9a-f]{24}$", ErrorMessage = "Seleccione una marca válida.")]
    public string? MarcaId { get; set; }
}

// Cuerpo de POST/PUT api/productos: usa los identificadores puros de Productos.
// Solo se arma después de validar el formulario, así que los campos obligatorios ya tienen valor.
public sealed record ProductoCuerpoDto(
    string Nombre,
    string? DescripcionEspecifica,
    bool EsPerecedero,
    DateTime? FechaVencimiento,
    int Stock,
    decimal PrecioVenta,
    decimal CostoAdquisicion,
    string CategoriaId,
    string MarcaId)
{
    public static ProductoCuerpoDto Desde(ProductoInput input) => new(
        input.Nombre,
        input.DescripcionEspecifica,
        input.EsPerecedero,
        input.FechaVencimiento,
        input.Stock ?? 0,
        input.PrecioVenta ?? 0,
        input.CostoAdquisicion ?? 0,
        input.CategoriaId ?? string.Empty,
        input.MarcaId ?? string.Empty);
}

public record CategoriaOptionDto(
    string Id,
    string Nombre);

public record MarcaOptionDto(
    string Id,
    string Nombre);

public record ProductoListItemDto(
    string Id,
    string Nombre,
    int Stock,
    decimal PrecioVenta,
    decimal CostoAdquisicionActual,
    string CategoriaId,
    string Categoria,
    string MarcaId,
    string Marca,
    bool EsPerecedero,
    bool Estado);

public record ProductoListadoDto(
    IReadOnlyList<ProductoListItemDto> Productos,
    IReadOnlyList<CategoriaOptionDto> Categorias,
    IReadOnlyList<MarcaOptionDto> Marcas);

public record ProductoFormularioDto(
    IReadOnlyList<CategoriaOptionDto> Categorias,
    IReadOnlyList<MarcaOptionDto> Marcas);

public record ProductoDetalleDto(
    string Id,
    string Nombre,
    string? DescripcionEspecifica,
    bool EsPerecedero,
    DateTime? FechaVencimiento,
    int Stock,
    decimal PrecioVenta,
    decimal CostoAdquisicionActual,
    string CategoriaId,
    string Categoria,
    string MarcaId,
    string Marca,
    int? UsuarioCreacionId,
    DateTime FechaCreacion,
    int? UsuarioModificacionId,
    DateTime? FechaModificacion);

public record ProductoEdicionDto(
    ProductoInput Input,
    IReadOnlyList<CategoriaOptionDto> Categorias,
    IReadOnlyList<MarcaOptionDto> Marcas);
