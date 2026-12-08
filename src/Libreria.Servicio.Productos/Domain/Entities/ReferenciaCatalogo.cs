namespace Libreria.Servicio.Productos.Domain.Entities;

public sealed class ReferenciaCatalogo
{
    public string Id { get; set; } = string.Empty;
    private string _nombre = string.Empty;

    public string Nombre
    {
        get => _nombre;
        set => _nombre = Texto.Normalizar(value);
    }
}