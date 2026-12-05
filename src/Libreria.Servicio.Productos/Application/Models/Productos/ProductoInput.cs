namespace Libreria.Servicio.Productos.Application.Models.Productos;

public sealed class ProductoInput
{
    public string Nombre { get; set; } = string.Empty;

    public string? DescripcionEspecifica { get; set; }

    public bool EsPerecedero { get; set; }

    public DateTime? FechaVencimiento { get; set; }

    public int Stock { get; set; }

    public decimal PrecioVenta { get; set; }

    public decimal CostoAdquisicion { get; set; }

    public string CategoriaId { get; set; } = string.Empty;

    public string MarcaId { get; set; } = string.Empty;
}