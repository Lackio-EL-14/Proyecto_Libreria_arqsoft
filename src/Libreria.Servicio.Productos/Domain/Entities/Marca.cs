namespace Libreria.Servicio.Productos.Domain.Entities;

public sealed class Marca
{
    public string Id { get; set; } = string.Empty;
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
    private string _paisOrigen = string.Empty;

    public string PaisOrigen
    {
        get => _paisOrigen;
        set => _paisOrigen = Texto.Normalizar(value);
    }
    private string? _sitioWeb;

    public string? SitioWeb
    {
        get => _sitioWeb;
        set => _sitioWeb = Texto.NormalizarOpcional(value);
    }
    public bool Estado { get; set; }

    public DateTime FechaCreacion { get; set; }
    public DateTime? FechaModificacion { get; set; }
    public int UsuarioCreacionId { get; set; }
    public int? UsuarioModificacionId { get; set; }
}