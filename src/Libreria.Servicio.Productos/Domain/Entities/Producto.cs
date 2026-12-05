namespace Libreria.Servicio.Productos.Domain.Entities;

public sealed class Producto
{
    public string Id { get; set; } = string.Empty;
    private string _nombre = string.Empty;

    public string Nombre
    {
        get => _nombre;
        set => _nombre = Texto.Normalizar(value);
    }
    private string? _descripcionEspecifica;

    public string? DescripcionEspecifica
    {
        get => _descripcionEspecifica;
        set => _descripcionEspecifica = Texto.NormalizarOpcional(value);
    }
    public DateTime? FechaVencimiento { get; set; }
    public bool EsPerecedero { get; set; }
    public int Stock { get; set; }
    public decimal PrecioVenta { get; set; }
    public decimal CostoAdquisicionActual { get; set; }
    public bool Estado { get; set; }

    public ReferenciaCatalogo Categoria { get; set; } = new();
    public ReferenciaCatalogo Marca { get; set; } = new();

    public List<HistoricoCosto> HistoricoCostos { get; set; } = [];

    public DateTime FechaCreacion { get; set; }
    public DateTime? FechaModificacion { get; set; }
    public int UsuarioCreacionId { get; set; }
    public int? UsuarioModificacionId { get; set; }
}