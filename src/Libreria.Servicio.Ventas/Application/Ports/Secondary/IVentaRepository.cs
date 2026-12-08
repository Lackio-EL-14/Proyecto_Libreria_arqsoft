using Libreria.Servicio.Ventas.Application.Models.Ventas;
using Libreria.Servicio.Ventas.Domain.Entities;

namespace Libreria.Servicio.Ventas.Application.Ports.Secondary;

/// <summary>Puerto secundario para persistir el agregado Venta sin exponer ADO.NET a la aplicación.</summary>
public interface IVentaRepository
{
    /// <summary>Inserta venta, líneas e historial inicial dentro de la unidad de trabajo activa.</summary>
    Task<int> CrearAsync(Venta venta, CancellationToken cancellationToken = default);

    /// <summary>Persiste una transición y su entrada de historial en la unidad de trabajo activa.</summary>
    Task<bool> ActualizarEstadoAsync(Venta venta, CancellationToken cancellationToken = default);

    Task<Venta?> ObtenerPorIdAsync(int ventaId, CancellationToken cancellationToken = default);
    Task<Venta?> ObtenerPorSolicitudIdAsync(Guid solicitudId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Serializa, dentro de la unidad de trabajo, los intentos con el mismo SolicitudId y devuelve la
    /// venta si otro intento ya la creó. Así el doble clic funciona incluso entre réplicas.
    /// </summary>
    Task<Venta?> ObtenerPorSolicitudIdParaCrearAsync(
        Guid solicitudId,
        CancellationToken cancellationToken = default);

    /// <summary>Lista una proyección por venta aplicando filtros y orden en la base de datos.</summary>
    Task<IReadOnlyList<VentaResumen>> ListarAsync(
        FiltroVentas filtro,
        CancellationToken cancellationToken = default);

    /// <summary>Lee y bloquea la fila dentro de la unidad de trabajo activa para cambiar su estado.</summary>
    Task<Venta?> ObtenerPorIdParaActualizarAsync(int ventaId, CancellationToken cancellationToken = default);
}
