namespace Libreria.Servicio.Proveedores.Domain;

public sealed class Proveedor
{
    private string _nit = string.Empty;
    private string _razonSocial = string.Empty;
    private string? _telefono;
    private string? _correo;

    public int ProveedorId { get; set; }

    public string Nit
    {
        get => _nit;
        set => _nit = Texto.Normalizar(value);
    }

    public string RazonSocial
    {
        get => _razonSocial;
        set => _razonSocial = Texto.Normalizar(value);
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

    public bool Estado { get; set; } = true;
    public DateTime FechaCreacion { get; set; }
    public int UsuarioCreacionId { get; set; }
    public DateTime? FechaModificacion { get; set; }
    public int? UsuarioModificacionId { get; set; }
    public ContactoProveedor? ContactoPrincipal { get; set; }
}
