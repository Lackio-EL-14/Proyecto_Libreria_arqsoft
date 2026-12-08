using System.Reflection;
using Libreria.Servicio.Ventas.Application.Factories;
using Libreria.Servicio.Ventas.Application.Models.Ventas;
using Libreria.Servicio.Ventas.Application.Ports.Secondary;
using Libreria.Servicio.Ventas.Domain.Entities;

namespace Libreria.Servicio.Ventas.Tests.Fakes;

internal sealed class VentaRepositoryFactoryFalsa : VentaRepositoryFactory
{
    private readonly IVentaRepository _repositorio;

    public VentaRepositoryFactoryFalsa(IVentaRepository repositorio)
    {
        _repositorio = repositorio;
    }

    public override IVentaRepository CrearRepositorio() => _repositorio;
}

internal sealed class VentaRepositoryFalso : IVentaRepository
{
    private readonly Dictionary<int, Venta> _ventas;

    public VentaRepositoryFalso()
    {
        var completada = CrearVenta(
            1,
            11,
            "1234567",
            "Ana Pérez",
            "AP",
            new DateTime(2026, 12, 1, 14, 0, 0, DateTimeKind.Utc));
        completada.Completar(2, Guid.NewGuid(), completada.FechaCreacion.AddMinutes(1));

        var pendiente = CrearVenta(
            2,
            12,
            "7654321",
            "Bruno Díaz",
            "BD",
            new DateTime(2026, 12, 2, 15, 0, 0, DateTimeKind.Utc));

        _ventas = new Dictionary<int, Venta>
        {
            [completada.VentaId] = completada,
            [pendiente.VentaId] = pendiente
        };
    }

    public Task<IReadOnlyList<VentaResumen>> ListarAsync(
        FiltroVentas filtro,
        CancellationToken cancellationToken = default)
    {
        IEnumerable<Venta> consulta = _ventas.Values;
        if (filtro.Desde.HasValue)
            consulta = consulta.Where(v => DateOnly.FromDateTime(v.FechaCreacion) >= filtro.Desde);
        if (filtro.Hasta.HasValue)
            consulta = consulta.Where(v => DateOnly.FromDateTime(v.FechaCreacion) <= filtro.Hasta);
        if (filtro.Estado.HasValue)
            consulta = consulta.Where(v => v.Estado == filtro.Estado);

        consulta = filtro.Orden switch
        {
            OrdenVentas.Total => filtro.Descendente
                ? consulta.OrderByDescending(v => v.Total).ThenByDescending(v => v.VentaId)
                : consulta.OrderBy(v => v.Total).ThenBy(v => v.VentaId),
            OrdenVentas.Cliente => filtro.Descendente
                ? consulta.OrderByDescending(v => v.ClienteRazonSocial).ThenByDescending(v => v.VentaId)
                : consulta.OrderBy(v => v.ClienteRazonSocial).ThenBy(v => v.VentaId),
            _ => filtro.Descendente
                ? consulta.OrderByDescending(v => v.FechaCreacion).ThenByDescending(v => v.VentaId)
                : consulta.OrderBy(v => v.FechaCreacion).ThenBy(v => v.VentaId)
        };

        IReadOnlyList<VentaResumen> resultado = consulta.Select(v => new VentaResumen(
            v.VentaId,
            v.FechaCreacion,
            v.ClienteId,
            v.ClienteCiNit,
            v.ClienteRazonSocial,
            v.Total,
            v.Estado.ToString(),
            v.VendedorIniciales)).ToArray();
        return Task.FromResult(resultado);
    }

    public Task<Venta?> ObtenerPorIdAsync(int ventaId, CancellationToken cancellationToken = default) =>
        Task.FromResult(_ventas.GetValueOrDefault(ventaId));

    public Task<Venta?> ObtenerPorSolicitudIdAsync(
        Guid solicitudId,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(_ventas.Values.SingleOrDefault(v => v.SolicitudId == solicitudId));

    public Task<Venta?> ObtenerPorSolicitudIdParaCrearAsync(
        Guid solicitudId,
        CancellationToken cancellationToken = default) =>
        ObtenerPorSolicitudIdAsync(solicitudId, cancellationToken);

    public Task<Venta?> ObtenerPorIdParaActualizarAsync(
        int ventaId,
        CancellationToken cancellationToken = default) =>
        ObtenerPorIdAsync(ventaId, cancellationToken);

    public Task<int> CrearAsync(Venta venta, CancellationToken cancellationToken = default)
    {
        var repetida = _ventas.Values.SingleOrDefault(v => v.SolicitudId == venta.SolicitudId);
        if (repetida is not null)
            return Task.FromResult(repetida.VentaId);

        var id = _ventas.Count == 0 ? 1 : _ventas.Keys.Max() + 1;
        AsignarId(venta, nameof(Venta.VentaId), id);
        _ventas.Add(id, venta);
        return Task.FromResult(id);
    }

    public Task<bool> ActualizarEstadoAsync(
        Venta venta,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(true);

    private static Venta CrearVenta(
        int id,
        int clienteId,
        string ciNit,
        string cliente,
        string iniciales,
        DateTime fecha)
    {
        var detalle = DetalleVenta.Crear(
            $"{id:x24}",
            $"Producto {id}",
            id,
            20m,
            15m).Valor;
        var venta = Venta.Crear(
            Guid.NewGuid(),
            clienteId,
            ciNit,
            cliente,
            [detalle],
            iniciales,
            2,
            fecha).Valor;

        AsignarId(venta, nameof(Venta.VentaId), id);
        AsignarId(detalle, nameof(DetalleVenta.DetalleVentaId), id * 10);
        return venta;
    }

    private static void AsignarId(object entidad, string propiedad, int valor) =>
        entidad.GetType()
            .GetProperty(propiedad, BindingFlags.Instance | BindingFlags.Public)!
            .SetValue(entidad, valor);
}
