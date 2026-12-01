using System.Text;
using System.Text.Json;
using Libreria.Servicio.Productos.Application.Mensajeria;
using Libreria.Servicio.Productos.Application.Abstractions;
using Libreria.Servicio.Productos.Domain;

using Libreria.Servicio.Productos.Infrastructure.Mensajeria;

namespace Libreria.Servicio.Productos.Tests.Mensajeria;

/// <summary>Eventos y estrategias de prueba para la mensajería de la saga.</summary>
internal static class MensajesDePrueba
{
    public static string Json(
        string? messageId = null,
        int ventaId = 4,
        int usuarioId = 2,
        string nombreUsuario = "vendedor",
        string fechaUtc = "2026-12-04T14:00:01Z",
        string? motivo = null) =>
        JsonSerializer.Serialize(new Dictionary<string, object?>
        {
            ["messageId"] = messageId ?? Guid.NewGuid().ToString(),
            ["ventaId"] = ventaId,
            ["usuarioId"] = usuarioId,
            ["nombreUsuario"] = nombreUsuario,
            ["fechaUtc"] = fechaUtc,
            ["motivo"] = motivo
        });

    public static ReadOnlyMemory<byte> Bytes(string json) => Encoding.UTF8.GetBytes(json);

    public static MensajeSaga Mensaje(string routingKey, string? json = null) =>
        MensajeSaga.Crear(routingKey, json ?? Json()).Valor;
}

/// <summary>Estrategia de prueba: registra lo que recibió y quién era el usuario actual en su scope.</summary>
internal sealed class ManejadorDePrueba(string routingKey, UsuarioActualDesdeMensaje usuarioActual, RegistroDeManejo registro) : IManejadorEvento
{
    public string RoutingKey { get; } = routingKey;

    public Task<Result> ManejarAsync(MensajeSaga mensaje, CancellationToken cancellationToken)
    {
        registro.Agregar(RoutingKey, mensaje, usuarioActual.UsuarioId, usuarioActual.NombreUsuario);
        return registro.Responder(RoutingKey);
    }
}

/// <summary>Lo que hicieron las estrategias de prueba (compartido entre scopes).</summary>
internal sealed class RegistroDeManejo
{
    private readonly object _bloqueo = new();
    private readonly List<(string RoutingKey, MensajeSaga Mensaje, int? UsuarioId, string? NombreUsuario)> _llamadas = [];

    /// <summary>Si se asigna, la estrategia lanza (falla inesperada).</summary>
    public Exception? Lanzar { get; set; }

    /// <summary>Si se asigna, la estrategia devuelve este error de negocio.</summary>
    public string? ErrorDeNegocio { get; set; }

    public TaskCompletionSource<MensajeSaga> PrimeraLlamada { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public IReadOnlyList<(string RoutingKey, MensajeSaga Mensaje, int? UsuarioId, string? NombreUsuario)> Llamadas
    {
        get
        {
            lock (_bloqueo)
            {
                return _llamadas.ToList();
            }
        }
    }

    public void Agregar(string routingKey, MensajeSaga mensaje, int? usuarioId, string? nombreUsuario)
    {
        lock (_bloqueo)
        {
            _llamadas.Add((routingKey, mensaje, usuarioId, nombreUsuario));
        }

        PrimeraLlamada.TrySetResult(mensaje);
    }

    public Task<Result> Responder(string routingKey)
    {
        if (Lanzar is not null)
        {
            throw Lanzar;
        }

        return Task.FromResult(ErrorDeNegocio is null ? Result.Success() : Result.Error(ErrorDeNegocio));
    }
}
