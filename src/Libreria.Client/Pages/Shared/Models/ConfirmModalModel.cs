namespace Libreria.Client.Pages.Shared.Models;

public sealed class ConfirmModalModel
{
    public required string Id { get; init; }
    public required string Titulo { get; init; }
    public required string MensajePrincipal { get; init; }
    public string? MensajeAdvertencia { get; init; }
    public string TextoBotonConfirmar { get; init; } = "Confirmar";
    public string TextoBotonCancelar { get; init; } = "Cancelar";
    public string Handler { get; init; } = "DarDeBaja";
    /// <summary>Nombre del campo oculto que lleva el Id puro del registro al handler (por defecto, <c>id</c>).</summary>
    public string CampoIdentificador { get; init; } = "id";
    public string? UrlAccion { get; init; }
    public string? VistaContenido { get; init; }
    public object? ModeloContenido { get; init; }
    public string ClaseBotonConfirmar { get; init; } = "btn--danger";

    // Compatibilidad con nombres de propiedad alternativos
    public string Mensaje => MensajePrincipal;
    public string TextoConfirmar => TextoBotonConfirmar;
    public string TextoCancelar => TextoBotonCancelar;
}
