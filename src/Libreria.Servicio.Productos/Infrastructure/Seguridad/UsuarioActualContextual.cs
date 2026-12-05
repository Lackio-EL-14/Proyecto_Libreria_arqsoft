using Libreria.Servicio.Productos.Application.Abstractions;
using Libreria.Servicio.Productos.Infrastructure.Mensajeria;

namespace Libreria.Servicio.Productos.Infrastructure.Seguridad;

/// <summary>
/// Selecciona el origen de la identidad de auditoría
/// al consultar sus propiedades, no al resolver
/// la dependencia desde el contenedor de DI.
/// </summary>
public sealed class UsuarioActualContextual(
    ContextoMensaje contexto,
    UsuarioActualDesdeToken desdeToken,
    UsuarioActualDesdeMensaje desdeMensaje)
    : IUsuarioActual
{
    private IUsuarioActual Origen =>
        contexto.HayMensaje
            ? desdeMensaje
            : desdeToken;

    public int? UsuarioId => Origen.UsuarioId;

    public string? NombreUsuario => Origen.NombreUsuario;

    public string? Iniciales => Origen.Iniciales;
}
