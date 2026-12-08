namespace Libreria.Servicio.Clientes.Domain;

public class Cliente
{
    private string _ciNit = string.Empty;
    private string _razonSocial = string.Empty;
    private string? _correo;

    public int ClienteId { get; set; }

    public string CiNit
    {
        get => _ciNit;
        set => _ciNit = Texto.Normalizar(value);
    }

    public string RazonSocial
    {
        get => _razonSocial;
        set => _razonSocial = Texto.Normalizar(value);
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
}
