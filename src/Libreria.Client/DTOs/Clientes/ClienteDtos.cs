using System.ComponentModel.DataAnnotations;

namespace Libreria.Client.DTOs.Clientes;

public class ClienteInput
{
    [Display(Name = "CI/NIT")]
    [Required(ErrorMessage = "El CI/NIT es obligatorio.")]
    [StringLength(30, ErrorMessage = "El CI/NIT no puede superar los 30 caracteres.")]
    public string CiNit { get; set; } = string.Empty;

    [Display(Name = "Razón social")]
    [Required(ErrorMessage = "La razón social es obligatoria.")]
    [StringLength(200, ErrorMessage = "La razón social no puede superar los 200 caracteres.")]
    public string RazonSocial { get; set; } = string.Empty;

    [Display(Name = "Correo electrónico")]
    [StringLength(254, ErrorMessage = "El correo no puede superar los 254 caracteres.")]
    [EmailAddress(ErrorMessage = "Ingrese un correo electrónico válido.")]
    public string? Correo { get; set; }
}

public record ClienteDetalleDto(
    int Id,
    string CiNit,
    string RazonSocial,
    string? Correo,
    bool Estado,
    DateTime FechaCreacion,
    int? UsuarioCreacionId,
    DateTime? FechaModificacion,
    int? UsuarioModificacionId);

public enum EstadoFiltroClientes
{
    Activos,
    Inactivos,
    Todos
}

public enum OrdenClientes
{
    RazonSocial,
    CiNit,
    Correo,
    FechaCreacion
}

public sealed record FiltroClientes(
    string? Busqueda = null,
    EstadoFiltroClientes Estado = EstadoFiltroClientes.Activos,
    OrdenClientes Orden = OrdenClientes.RazonSocial,
    bool Descendente = false);

public sealed record CambioEstadoClienteDto(bool Activo);
