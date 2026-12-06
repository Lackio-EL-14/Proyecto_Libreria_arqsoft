using System.Globalization;
using System.Text.RegularExpressions;
using Libreria.Client.Adapters.Usuarios;
using Libreria.Client.Adapters.Ventas;
using Libreria.Client.DTOs.Common;
using Libreria.Client.DTOs.Usuarios;
using Libreria.Client.DTOs.Ventas;
using Libreria.Client.Formato;
using Libreria.Client.Seguridad;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Libreria.Client.Pages.Ventas;

public sealed partial class IndexModel : PageModel
{
    private const string UnknownUserLabel = "Usuario no disponible";
    private const int MinAnnulmentReasonLength = 10;
    private const int MaxAnnulmentReasonLength = 250;

    private static readonly Dictionary<string, string> StateBadgeClasses = new(StringComparer.OrdinalIgnoreCase)
    {
        [EstadosVenta.Completada] = "badge--accent",
        [EstadosVenta.Pendiente] = "badge--warning",
        [EstadosVenta.Anulando] = "badge--info",
        [EstadosVenta.Rechazada] = "badge--danger",
        [EstadosVenta.Anulada] = string.Empty
    };

    private readonly IVentasApi _ventas;
    private readonly IUsuariosApi _usuarios;
    private readonly IUrlProtector _protector;

    public IndexModel(IVentasApi ventas, IUsuariosApi usuarios, IUrlProtector protector)
    {
        _ventas = ventas;
        _usuarios = usuarios;
        _protector = protector;
    }

    [BindProperty(SupportsGet = true)]
    public DateOnly? Desde { get; set; }

    [BindProperty(SupportsGet = true)]
    public DateOnly? Hasta { get; set; }

    [BindProperty(SupportsGet = true)]
    public string? Estado { get; set; }

    [BindProperty(SupportsGet = true)]
    public OrdenVentas Orden { get; set; } = OrdenVentas.Fecha;

    [BindProperty(SupportsGet = true)]
    public bool Descendente { get; set; } = true;

    public IReadOnlyList<VentaResumenDto> Ventas { get; private set; } = [];

    public string? MensajeErrorFiltro { get; private set; }

    public bool EsAdministrador => User.IsInRole(RolesSistema.Administrador);

    public bool HayFiltros => HasDateOrStateFilter() || HasCustomOrder();

    public bool TieneVentasEnProceso => Ventas.Any(venta => !EstadosVenta.EsFinal(venta.Estado));

    public string ProtegerId(int id) =>
        _protector.Cifrar(id.ToString(CultureInfo.InvariantCulture));

    public string EstadoBadgeClass(string estado) =>
        StateBadgeClasses.GetValueOrDefault(estado, string.Empty);

    public bool PuedeVerComprobante(VentaResumenDto venta) =>
        string.Equals(venta.Estado, EstadosVenta.Completada, StringComparison.OrdinalIgnoreCase)
        || string.Equals(venta.Estado, EstadosVenta.Anulada, StringComparison.OrdinalIgnoreCase);

    public bool PuedeAnular(VentaResumenDto venta) =>
        EsAdministrador
        && string.Equals(venta.Estado, EstadosVenta.Completada, StringComparison.OrdinalIgnoreCase);

    public Dictionary<string, string?> RutaActual() => new()
    {
        ["desde"] = FormatDateRoute(Desde),
        ["hasta"] = FormatDateRoute(Hasta),
        ["estado"] = Estado,
        ["orden"] = Orden.ToString(),
        ["descendente"] = Descendente.ToString().ToLowerInvariant()
    };

    public Dictionary<string, string?> RutaOrden(OrdenVentas columna) => new()
    {
        ["desde"] = FormatDateRoute(Desde),
        ["hasta"] = FormatDateRoute(Hasta),
        ["estado"] = Estado,
        ["orden"] = columna.ToString(),
        ["descendente"] = NextSortDirection(columna).ToString().ToLowerInvariant()
    };

    public string AriaSort(OrdenVentas columna) =>
        columna != Orden ? "none" : FormatSortDirection(Descendente);

    public string IndicadorOrden(OrdenVentas columna) =>
        columna != Orden ? string.Empty : FormatSortArrow(Descendente);

    public async Task OnGetAsync(CancellationToken ct)
    {
        Estado = NormalizeState(Estado);
        if (HasInvalidDateRange())
        {
            MensajeErrorFiltro = "La fecha hasta no puede ser anterior a la fecha desde.";
            return;
        }

        Ventas = await _ventas.ObtenerVentasAsync(
            new FiltroVentas(Desde, Hasta, Estado, Orden, Descendente),
            ct);
    }

    public async Task<IActionResult> OnGetDetalleAsync(string? id, CancellationToken ct)
    {
        if (TryDecryptId(id) is not int ventaId)
        {
            return BadRequest(new { mensaje = "El identificador de la venta no es válido." });
        }

        return await LoadEnrichedDetailAsync(ventaId, ct);
    }

    public async Task<IActionResult> OnGetEstadoAsync(string? id, CancellationToken ct)
    {
        if (TryDecryptId(id) is not int ventaId)
        {
            return BadRequest(new { mensaje = "El identificador de la venta no es válido." });
        }

        return await LoadSaleStateAsync(ventaId, ct);
    }

    public async Task<IActionResult> OnPostAnularAsync(string? id, string? motivo, CancellationToken ct)
    {
        if (!EsAdministrador)
        {
            return Forbid();
        }

        if (TryDecryptId(id) is not int ventaId)
        {
            return BadRequest();
        }

        return await ProcessAnnulmentAsync(ventaId, motivo, ct);
    }

    private async Task<IActionResult> ProcessAnnulmentAsync(int ventaId, string? motivo, CancellationToken ct)
    {
        var normalizedReason = NormalizeReason(motivo);
        if (!IsValidReasonLength(normalizedReason))
        {
            TempData["MensajeError"] = "El motivo de anulación debe tener entre 10 y 250 caracteres.";
            return RedirectToPage("./Index", RutaActual());
        }

        return await SendAnnulmentRequestAsync(ventaId, normalizedReason, ct);
    }

    private async Task<IActionResult> SendAnnulmentRequestAsync(int ventaId, string reason, CancellationToken ct)
    {
        var resultado = await _ventas.AnularVentaAsync(ventaId, new AnularVentaInput(reason), ct);
        ApplyAnnulmentOutcome(resultado);
        return RedirectToPage("./Index", RutaActual());
    }

    private void ApplyAnnulmentOutcome(ResultadoApi resultado)
    {
        if (resultado.Exitoso)
        {
            TempData["MensajeExito"] = "Solicitud de anulación enviada. Procesando la restauración de stock...";
        }
        else if (resultado.NoEncontrado)
        {
            TempData["MensajeError"] = "La venta especificada no existe.";
        }
        else
        {
            TempData["MensajeError"] = ResolveFirstError(resultado);
        }
    }

    private static string ResolveFirstError(ResultadoApi resultado) =>
        resultado.Errores.Values.FirstOrDefault()
        ?? "No se pudo solicitar la anulación de la venta. Intente nuevamente.";

    private static string NormalizeReason(string? reason) =>
        string.IsNullOrWhiteSpace(reason) ? string.Empty : WhitespaceRegex().Replace(reason.Trim(), " ");

    private static bool IsValidReasonLength(string reason) =>
        reason.Length >= MinAnnulmentReasonLength && reason.Length <= MaxAnnulmentReasonLength;

    [GeneratedRegex(@"\s+")]
    private static partial Regex WhitespaceRegex();

    private async Task<IActionResult> LoadEnrichedDetailAsync(int ventaId, CancellationToken ct)
    {
        var detalle = await _ventas.ObtenerVentaAsync(ventaId, ct);
        if (detalle is null)
        {
            return NotFound(new { mensaje = "La venta solicitada no existe." });
        }

        return new JsonResult(await BuildDetailPayloadAsync(detalle, ct));
    }

    private async Task<IActionResult> LoadSaleStateAsync(int ventaId, CancellationToken ct)
    {
        var estado = await _ventas.ObtenerEstadoAsync(ventaId, ct);
        if (estado is null)
        {
            return NotFound(new { mensaje = "La venta solicitada no existe." });
        }

        return new JsonResult(new
        {
            id = estado.Id,
            estado = estado.Estado,
            motivo = estado.Motivo,
            esFinal = EstadosVenta.EsFinal(estado.Estado),
            claseBadge = EstadoBadgeClass(estado.Estado)
        });
    }

    private async Task<object> BuildDetailPayloadAsync(VentaDetalleDto detalle, CancellationToken ct)
    {
        var userNames = await _usuarios.ObtenerNombresAsync(CollectUserIds(detalle), ct);
        var includeProfit = EsAdministrador;

        return new
        {
            id = detalle.Id,
            fechaCreacion = FechaLocal.Mostrar(detalle.FechaCreacion),
            clienteCiNit = detalle.ClienteCiNit,
            clienteRazonSocial = detalle.ClienteRazonSocial,
            total = detalle.Total,
            estado = detalle.Estado,
            claseBadge = EstadoBadgeClass(detalle.Estado),
            vendedorIniciales = detalle.VendedorIniciales,
            motivoRechazo = detalle.MotivoRechazo,
            fechaAnulacion = FormatOptionalDate(detalle.FechaAnulacion),
            motivoAnulacion = detalle.MotivoAnulacion,
            anuladoPor = ResolveOptionalUserName(userNames, detalle.UsuarioAnulacionId),
            creadoPor = ResolveUserName(userNames, detalle.UsuarioCreacionId),
            fechaModificacion = FormatOptionalDate(detalle.FechaModificacion),
            modificadoPor = ResolveOptionalUserName(userNames, detalle.UsuarioModificacionId),
            esAdministrador = includeProfit,
            ganancia = includeProfit ? detalle.Ganancia : null,
            lineas = detalle.Lineas.Select(linea => MapLine(linea, includeProfit)).ToList(),
            historial = detalle.Historial.Select(item => MapHistoryItem(item, userNames)).ToList()
        };
    }

    private static IReadOnlyCollection<int> CollectUserIds(VentaDetalleDto detalle)
    {
        var ids = new HashSet<int> { detalle.UsuarioCreacionId };
        AddIfHasValue(ids, detalle.UsuarioModificacionId);
        AddIfHasValue(ids, detalle.UsuarioAnulacionId);
        foreach (var item in detalle.Historial)
        {
            ids.Add(item.UsuarioId);
        }

        return ids;
    }

    private static void AddIfHasValue(HashSet<int> ids, int? userId)
    {
        if (userId.HasValue)
        {
            ids.Add(userId.Value);
        }
    }

    private static object MapLine(DetalleVentaDto linea, bool includeProfit) => new
    {
        productoNombre = linea.ProductoNombre,
        cantidad = linea.Cantidad,
        precioUnitario = linea.PrecioUnitario,
        importe = linea.Importe,
        ganancia = includeProfit ? linea.Ganancia : null
    };

    private static object MapHistoryItem(
        HistorialEstadoVentaDto item,
        IReadOnlyDictionary<int, string> userNames) => new
    {
        transicion = FormatTransition(item.EstadoAnterior, item.EstadoNuevo),
        estadoNuevo = item.EstadoNuevo,
        motivo = item.Motivo,
        usuario = ResolveUserName(userNames, item.UsuarioId),
        fecha = FechaLocal.Mostrar(item.Fecha)
    };

    private static string FormatTransition(string? previousState, string newState) =>
        string.IsNullOrWhiteSpace(previousState) ? $"Inicio → {newState}" : $"{previousState} → {newState}";

    private static string ResolveUserName(IReadOnlyDictionary<int, string> names, int userId) =>
        names.TryGetValue(userId, out var name) ? name : UnknownUserLabel;

    private static string? ResolveOptionalUserName(IReadOnlyDictionary<int, string> names, int? userId) =>
        userId.HasValue ? ResolveUserName(names, userId.Value) : null;

    private static string? FormatOptionalDate(DateTime? date) =>
        date.HasValue ? FechaLocal.Mostrar(date.Value) : null;

    private static string? FormatDateRoute(DateOnly? date) =>
        date?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static string? NormalizeState(string? state) =>
        string.IsNullOrWhiteSpace(state) ? null : state.Trim();

    private bool HasInvalidDateRange() =>
        HasBothDates() && Hasta!.Value < Desde!.Value;

    private bool HasBothDates() => Desde.HasValue && Hasta.HasValue;

    private bool HasDateOrStateFilter() =>
        HasDateFilter() || !string.IsNullOrWhiteSpace(Estado);

    private bool HasDateFilter() => Desde.HasValue || Hasta.HasValue;

    private bool HasCustomOrder() =>
        Orden != OrdenVentas.Fecha || !Descendente;

    private bool NextSortDirection(OrdenVentas columna) =>
        columna == Orden ? !Descendente : true;

    private static string FormatSortDirection(bool descendente) =>
        descendente ? "descending" : "ascending";

    private static string FormatSortArrow(bool descendente) =>
        descendente ? "▼" : "▲";

    private int? TryDecryptId(string? protectedId)
    {
        if (string.IsNullOrWhiteSpace(protectedId))
        {
            return null;
        }

        return ParsePositiveInt(_protector.Descifrar(protectedId));
    }

    private static int? ParsePositiveInt(string? decrypted) =>
        int.TryParse(decrypted, NumberStyles.None, CultureInfo.InvariantCulture, out var id) && id > 0
            ? id
            : null;
}
