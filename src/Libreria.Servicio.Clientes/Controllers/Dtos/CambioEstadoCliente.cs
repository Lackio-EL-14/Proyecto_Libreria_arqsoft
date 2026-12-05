using System.ComponentModel.DataAnnotations;

namespace Libreria.Servicio.Clientes.Controllers.Dtos;

public sealed class CambioEstadoCliente
{
    [Required(ErrorMessage = "Indique si el cliente queda activo o inactivo.")]
    public bool? Activo { get; set; }
}
