using Libreria.Servicio.Productos.Application.Abstractions;

namespace Libreria.Servicio.Productos.Infrastructure.Repositories;

internal static class AuditoriaRepositorio
{
    public static int ExigirUsuarioId(this IUsuarioActual usuarioActual)
    {
        if (usuarioActual.UsuarioId is int id && id > 0)
            return id;

        throw new InvalidOperationException(
            "No existe un usuario válido para registrar la auditoría.");
    }
}
