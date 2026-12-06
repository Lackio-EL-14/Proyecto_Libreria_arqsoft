namespace Libreria.Servicio.Productos.Domain.Entities;

public sealed class Categoria
{
    public string Id { get; set; } = string.Empty;
    private string _codigo = string.Empty;

    public string Codigo
    {
        get => _codigo;
        set => _codigo = Texto.Normalizar(value);
    }
    private string _nombre = string.Empty;

    public string Nombre
    {
        get => _nombre;
        set => _nombre = Texto.Normalizar(value);
    }
    private string? _descripcion;

    public string? Descripcion
    {
        get => _descripcion;
        set => _descripcion = Texto.NormalizarOpcional(value);
    }
    private string _ubicacion = string.Empty;

    public string Ubicacion
    {
        get => _ubicacion;
        set => _ubicacion = Texto.Normalizar(value);
    }
    public bool Estado { get; set; }

    public DateTime FechaCreacion { get; set; }
    public DateTime? FechaModificacion { get; set; }
    public int UsuarioCreacionId { get; set; }
    public int? UsuarioModificacionId { get; set; }
}