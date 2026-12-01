using Libreria.Servicio.Productos.Application.Mensajeria;

namespace Libreria.Servicio.Productos.Infrastructure.Mensajeria;

/// <summary>
/// El mensaje que se está procesando en este <i>scope</i> (uno por mensaje). Fuera del consumidor,
/// en una petición HTTP, está vacío.
/// </summary>
public sealed class ContextoMensaje
{
    public MensajeSaga? Actual { get; private set; }

    public bool HayMensaje => Actual is not null;

    public void Establecer(MensajeSaga mensaje)
    {
        ArgumentNullException.ThrowIfNull(mensaje);
        if (Actual is not null)
        {
            throw new InvalidOperationException("Este scope ya tiene un mensaje: se crea un scope por mensaje.");
        }

        Actual = mensaje;
    }
}
