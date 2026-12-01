namespace Libreria.Client.DTOs.Ventas;

// Contrato del MS Ventas (docs/planning_sagas.md, secciones 3.1 y 3.5). Ids puros: la venta es un
// int, el cliente es el Id del MS Clientes (int) y el producto, el _id de Mongo (string de 24).
// La auditoría guarda el Id del usuario en el MS Usuarios (int).

/// <summary>Estados de la venta en la saga.</summary>
public static class EstadosVenta
{
    public const string Pendiente = "Pendiente";
    public const string Completada = "Completada";
    public const string Rechazada = "Rechazada";
    public const string Anulando = "Anulando";
    public const string Anulada = "Anulada";

    public static readonly IReadOnlyList<string> Todos = [Pendiente, Completada, Rechazada, Anulando, Anulada];

    /// <summary>La saga ya terminó: no hace falta seguir consultando el estado.</summary>
    public static bool EsFinal(string estado) =>
        estado is Completada or Rechazada or Anulada;
}

/// <summary>Cuerpo de <c>POST api/ventas</c>. <see cref="SolicitudId"/> se conserva al reintentar (idempotencia).</summary>
public sealed record RegistrarVentaInput(
    Guid SolicitudId,
    int ClienteId,
    IReadOnlyList<LineaVentaInput> Lineas);

public sealed record LineaVentaInput(string ProductoId, int Cantidad);

/// <summary>Respuesta 202 de <c>POST api/ventas</c>: la venta queda «Pendiente» mientras corre la saga.</summary>
public sealed record VentaRegistradaDto(int Id, string Estado);

/// <summary>Respuesta de <c>GET api/ventas/{id}/estado</c>, para seguir la saga desde el Front.</summary>
public sealed record EstadoVentaDto(int Id, string Estado, string? Motivo);

/// <summary>Una fila del listado (<c>GET api/ventas</c>): solo datos generales.</summary>
public sealed record VentaResumenDto(
    int Id,
    DateTime FechaCreacion,
    int ClienteId,
    string ClienteCiNit,
    string ClienteRazonSocial,
    decimal Total,
    string Estado,
    string VendedorIniciales);

/// <summary>Todos los datos de la venta para el modal de solo lectura (<c>GET api/ventas/{id}</c>).</summary>
public sealed record VentaDetalleDto(
    int Id,
    DateTime FechaCreacion,
    int ClienteId,
    string ClienteCiNit,
    string ClienteRazonSocial,
    decimal Total,
    string Estado,
    string VendedorIniciales,
    string? MotivoRechazo,
    DateTime? FechaAnulacion,
    string? MotivoAnulacion,
    int? UsuarioAnulacionId,
    int UsuarioCreacionId,
    DateTime? FechaModificacion,
    int? UsuarioModificacionId,
    // Solo la ve el Administrador; para el Vendedor llega null.
    decimal? Ganancia,
    IReadOnlyList<DetalleVentaDto> Lineas,
    IReadOnlyList<HistorialEstadoVentaDto> Historial);

public sealed record DetalleVentaDto(
    int Id,
    string ProductoId,
    string ProductoNombre,
    int Cantidad,
    decimal PrecioUnitario,
    decimal Importe,
    decimal? Ganancia);

/// <summary>Bitácora de la saga: cada cambio de estado con el usuario que lo originó.</summary>
public sealed record HistorialEstadoVentaDto(
    string? EstadoAnterior,
    string EstadoNuevo,
    string? Motivo,
    int UsuarioId,
    DateTime Fecha);

/// <summary>Cuerpo de <c>POST api/ventas/{id}/anular</c> (motivo de 10 a 250 caracteres).</summary>
public sealed record AnularVentaInput(string Motivo);

public enum OrdenVentas
{
    Fecha,
    Total,
    Cliente
}

/// <summary>Filtros del listado. Por defecto: todas las ventas, de la más reciente a la más antigua.</summary>
public sealed record FiltroVentas(
    DateOnly? Desde = null,
    DateOnly? Hasta = null,
    string? Estado = null,
    OrdenVentas Orden = OrdenVentas.Fecha,
    bool Descendente = true);
