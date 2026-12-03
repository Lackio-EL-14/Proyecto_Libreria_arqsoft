namespace Libreria.Servicio.Ventas.Domain.Entities;

/// <summary>Raíz de agregado que controla las invariantes y transiciones de la venta.</summary>
public sealed class Venta
{
    private const decimal MaximoTotalSql = 9_999_999_999.99m;
    private readonly List<DetalleVenta> _detalles = [];
    private readonly List<HistorialEstadoVenta> _historial = [];
    private Venta() { }

    public int VentaId { get; internal set; }
    public Guid SolicitudId { get; private set; }
    public int ClienteId { get; private set; }
    public string ClienteCiNit { get; private set; } = string.Empty;
    public string ClienteRazonSocial { get; private set; } = string.Empty;
    public decimal Total { get; private set; }
    public EstadoVenta Estado { get; private set; }
    public string? MotivoRechazo { get; private set; }
    public string VendedorIniciales { get; private set; } = string.Empty;
    public DateTime? FechaAnulacion { get; private set; }
    public string? MotivoAnulacion { get; private set; }
    public int? UsuarioAnulacionId { get; private set; }
    public DateTime FechaCreacion { get; private set; }
    public int UsuarioCreacionId { get; private set; }
    public DateTime? FechaModificacion { get; private set; }
    public int? UsuarioModificacionId { get; private set; }
    public IReadOnlyList<DetalleVenta> Detalles => _detalles;
    public IReadOnlyList<HistorialEstadoVenta> Historial => _historial;

    public static Result<Venta> Crear(
        Guid solicitudId,
        int clienteId,
        string? clienteCiNit,
        string? clienteRazonSocial,
        IEnumerable<DetalleVenta>? detalles,
        string? vendedorIniciales,
        int usuarioCreacionId,
        DateTime? fechaCreacion = null)
    {
        var ciNit = Texto.Normalizar(clienteCiNit);
        var razonSocial = Texto.Normalizar(clienteRazonSocial);
        var iniciales = Texto.Normalizar(vendedorIniciales).ToUpperInvariant();
        var lineas = detalles?.ToList() ?? [];
        var errores = new Dictionary<string, string>();

        if (solicitudId == Guid.Empty)
            errores[nameof(SolicitudId)] = "La solicitud necesita un identificador.";
        if (clienteId <= 0)
            errores[nameof(ClienteId)] = "El cliente no es válido.";
        if (ciNit.Length is 0 or > 20)
            errores[nameof(ClienteCiNit)] = "El CI o NIT es obligatorio y admite hasta 20 caracteres.";
        if (razonSocial.Length is 0 or > 200)
            errores[nameof(ClienteRazonSocial)] = "La razón social es obligatoria y admite hasta 200 caracteres.";
        if (iniciales.Length is 0 or > 10)
            errores[nameof(VendedorIniciales)] = "Las iniciales son obligatorias y admiten hasta 10 caracteres.";
        if (usuarioCreacionId <= 0)
            errores[nameof(UsuarioCreacionId)] = "El usuario de creación no es válido.";
        if (lineas.Count == 0)
            errores[nameof(Detalles)] = "La venta debe contener al menos una línea.";
        else if (lineas.GroupBy(linea => linea.ProductoId).Any(grupo => grupo.Count() > 1))
            errores[nameof(Detalles)] = "Un producto no puede repetirse en la venta.";

        var total = lineas.Sum(linea => linea.Importe);
        if (total < 0 || total > MaximoTotalSql)
            errores[nameof(Total)] = "El total de la venta excede el valor permitido.";
        if (errores.Count > 0)
            return Result<Venta>.Fallo(Result.Validacion(errores));

        var fecha = AsegurarUtc(fechaCreacion ?? DateTime.UtcNow);
        var venta = new Venta
        {
            SolicitudId = solicitudId,
            ClienteId = clienteId,
            ClienteCiNit = ciNit,
            ClienteRazonSocial = razonSocial,
            Total = total,
            Estado = EstadoVenta.Pendiente,
            VendedorIniciales = iniciales,
            FechaCreacion = fecha,
            UsuarioCreacionId = usuarioCreacionId
        };
        venta._detalles.AddRange(lineas);
        venta.RegistrarHistorial(null, EstadoVenta.Pendiente, null, usuarioCreacionId, fecha, null);
        return Result<Venta>.Exito(venta);
    }

    public Result Completar(int usuarioId, Guid messageId, DateTime? fecha = null) =>
        TransicionarDesdeEvento(EstadoVenta.Pendiente, EstadoVenta.Completada,
            usuarioId, messageId, null, fecha);

    public Result Rechazar(string? motivo, int usuarioId, Guid messageId, DateTime? fecha = null)
    {
        var motivoNormalizado = Texto.Normalizar(motivo);
        if (motivoNormalizado.Length is 0 or > 250)
            return Result.Validacion(nameof(MotivoRechazo),
                "El motivo del rechazo es obligatorio y admite hasta 250 caracteres.");

        var resultado = TransicionarDesdeEvento(EstadoVenta.Pendiente, EstadoVenta.Rechazada,
            usuarioId, messageId, motivoNormalizado, fecha);
        if (resultado.IsSuccess)
            MotivoRechazo = motivoNormalizado;
        return resultado;
    }

    public Result SolicitarAnulacion(string? motivo, int usuarioId, DateTime? fecha = null)
    {
        var motivoNormalizado = Texto.Normalizar(motivo);
        if (motivoNormalizado.Length is < 10 or > 250)
            return Result.Validacion(nameof(MotivoAnulacion),
                "El motivo de anulación debe tener entre 10 y 250 caracteres.");

        var resultado = Transicionar(EstadoVenta.Completada, EstadoVenta.Anulando,
            usuarioId, motivoNormalizado, null, fecha);
        if (resultado.IsSuccess)
        {
            MotivoAnulacion = motivoNormalizado;
            UsuarioAnulacionId = usuarioId;
        }
        return resultado;
    }

    public Result ConfirmarAnulacion(int usuarioId, Guid messageId, DateTime? fecha = null)
    {
        var resultado = TransicionarDesdeEvento(EstadoVenta.Anulando, EstadoVenta.Anulada,
            usuarioId, messageId, null, fecha);
        if (resultado.IsSuccess)
        {
            FechaAnulacion = FechaModificacion;
            UsuarioAnulacionId = usuarioId;
        }
        return resultado;
    }

    public Result RegistrarRestauracionFallida(
        string? motivo,
        int usuarioId,
        Guid messageId,
        DateTime? fecha = null)
    {
        var motivoNormalizado = Texto.Normalizar(motivo);
        if (motivoNormalizado.Length is 0 or > 250)
            return Result.Validacion(nameof(MotivoRechazo),
                "El motivo del fallo de restauración es obligatorio y admite hasta 250 caracteres.");

        var resultado = TransicionarDesdeEvento(EstadoVenta.Anulando, EstadoVenta.Completada,
            usuarioId, messageId, motivoNormalizado, fecha);
        if (resultado.IsSuccess)
            MotivoRechazo = motivoNormalizado;
        return resultado;
    }

    internal static Venta Rehidratar(
        int ventaId,
        Guid solicitudId,
        int clienteId,
        string clienteCiNit,
        string clienteRazonSocial,
        decimal total,
        EstadoVenta estado,
        string? motivoRechazo,
        string vendedorIniciales,
        DateTime? fechaAnulacion,
        string? motivoAnulacion,
        int? usuarioAnulacionId,
        DateTime fechaCreacion,
        int usuarioCreacionId,
        DateTime? fechaModificacion,
        int? usuarioModificacionId,
        IEnumerable<DetalleVenta> detalles,
        IEnumerable<HistorialEstadoVenta> historial)
    {
        var venta = new Venta
        {
            VentaId = ventaId,
            SolicitudId = solicitudId,
            ClienteId = clienteId,
            ClienteCiNit = clienteCiNit,
            ClienteRazonSocial = clienteRazonSocial,
            Total = total,
            Estado = estado,
            MotivoRechazo = motivoRechazo,
            VendedorIniciales = vendedorIniciales,
            FechaAnulacion = fechaAnulacion,
            MotivoAnulacion = motivoAnulacion,
            UsuarioAnulacionId = usuarioAnulacionId,
            FechaCreacion = fechaCreacion,
            UsuarioCreacionId = usuarioCreacionId,
            FechaModificacion = fechaModificacion,
            UsuarioModificacionId = usuarioModificacionId
        };
        venta._detalles.AddRange(detalles);
        venta._historial.AddRange(historial);
        return venta;
    }

    private Result TransicionarDesdeEvento(
        EstadoVenta esperado,
        EstadoVenta nuevo,
        int usuarioId,
        Guid messageId,
        string? motivo,
        DateTime? fecha)
    {
        if (messageId == Guid.Empty)
            return Result.Validacion(nameof(HistorialEstadoVenta.MessageId),
                "El evento necesita un identificador.");
        return Transicionar(esperado, nuevo, usuarioId, motivo, messageId, fecha);
    }

    private Result Transicionar(
        EstadoVenta esperado,
        EstadoVenta nuevo,
        int usuarioId,
        string? motivo,
        Guid? messageId,
        DateTime? fecha)
    {
        if (Estado != esperado)
            return Result.Conflicto(nameof(Estado),
                $"La venta en estado {Estado} no puede pasar a {nuevo}.");
        if (usuarioId <= 0)
            return Result.Validacion(nameof(usuarioId), "El usuario no es válido.");

        var fechaUtc = AsegurarUtc(fecha ?? DateTime.UtcNow);
        Estado = nuevo;
        FechaModificacion = fechaUtc;
        UsuarioModificacionId = usuarioId;
        RegistrarHistorial(esperado, nuevo, motivo, usuarioId, fechaUtc, messageId);
        return Result.Exito();
    }

    private void RegistrarHistorial(
        EstadoVenta? anterior,
        EstadoVenta nuevo,
        string? motivo,
        int usuarioId,
        DateTime fecha,
        Guid? messageId) =>
        _historial.Add(new HistorialEstadoVenta(anterior, nuevo, motivo, usuarioId, fecha, messageId));

    private static DateTime AsegurarUtc(DateTime fecha) => fecha.Kind switch
    {
        DateTimeKind.Utc => fecha,
        DateTimeKind.Local => fecha.ToUniversalTime(),
        _ => DateTime.SpecifyKind(fecha, DateTimeKind.Utc)
    };
}
