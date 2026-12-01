namespace Libreria.Servicio.Reportes.Application.Abstractions;

/// <summary>
/// Puerto: quién pide el reporte. Reportes no tiene BD propia; el usuario se usa en el pie
/// «Reporte generado: usuario – fecha y hora» y para registrar quién lo generó.
/// </summary>
public interface IUsuarioActual
{
    /// <summary>Id puro del usuario en el MS Usuarios (claim <c>usuario_id</c>), o <c>null</c> si no hay usuario.</summary>
    int? UsuarioId { get; }

    string? NombreUsuario { get; }

    /// <summary>Iniciales (el comprobante nunca muestra el nombre completo del vendedor).</summary>
    string? Iniciales { get; }
}
