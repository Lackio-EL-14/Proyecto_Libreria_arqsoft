namespace Libreria.Servicio.Proveedores.Domain;

public sealed class ContactoProveedor
{
    private string _nombre = string.Empty;
    private string? _cargo;
    private string? _telefono;
    private string? _correo;

    public int ContactoProveedorId { get; set; }
    public int ProveedorId { get; set; }

    public string Nombre
    {
        get => _nombre;
        set => _nombre = Texto.Normalizar(value);
    }

    public string? Cargo
    {
        get => _cargo;
        set => _cargo = Texto.NormalizarOpcional(value);
    }

    public string? Telefono
    {
        get => _telefono;
        set => _telefono = Texto.NormalizarOpcional(value);
    }

    public string? Correo
    {
        get => _correo;
        set => _correo = Texto.NormalizarOpcional(value);
    }

    public bool EsPrincipal { get; set; } = true;
    public DateTime FechaCreacion { get; set; }
    public int UsuarioCreacionId { get; set; }
    public DateTime? FechaModificacion { get; set; }
    public int? UsuarioModificacionId { get; set; }
}
