namespace Libreria.Servicio.Ventas.Application.Ports.Secondary;

/// <summary>
/// Puerto secundario: quién está operando. La bitácora guarda <see cref="UsuarioId"/> (Id puro del
/// usuario en el MS Usuarios) en UsuarioCreacionId, UsuarioModificacionId y UsuarioAnulacionId.
/// </summary>
/// <remarks>
/// En HTTP lo implementa el adaptador que lee el claim <c>usuario_id</c> del JWT; en la saga, el que
/// arma el usuario desde el evento (<c>UsuarioActualDesdeMensaje</c>, US-144).
/// </remarks>
public interface IUsuarioActual
{
    /// <summary>Id del usuario en el MS Usuarios, o <c>null</c> si no hay usuario identificado.</summary>
    int? UsuarioId { get; }

    string? NombreUsuario { get; }

    /// <summary>Iniciales para el comprobante (el vendedor nunca aparece con su nombre completo).</summary>
    string? Iniciales { get; }
}
