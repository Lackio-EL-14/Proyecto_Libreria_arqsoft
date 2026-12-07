using System.Data;
using System.Data.Common;
using Libreria.Servicio.Ventas.Application.Models.Ventas;
using Libreria.Servicio.Ventas.Application.Ports.Secondary;
using Libreria.Servicio.Ventas.Domain;
using Libreria.Servicio.Ventas.Domain.Entities;
using Libreria.Servicio.Ventas.Infrastructure.Connection;

namespace Libreria.Servicio.Ventas.Infrastructure.Repositories;

/// <summary>Adaptador ADO.NET de Ventas. Toda escritura participa de la SesionSql del scope.</summary>
public sealed class VentaRepository : IVentaRepository
{
    private readonly IDbConnectionFactory _conexiones;
    private readonly SesionSql _sesion;

    public VentaRepository(IDbConnectionFactory conexiones, SesionSql sesion)
    {
        _conexiones = conexiones;
        _sesion = sesion;
    }

    public async Task<int> CrearAsync(Venta venta, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(venta);
        await using var comando = _sesion.CrearComando();
        comando.CommandText = """
            INSERT INTO dbo.Venta
                (SolicitudId, ClienteId, ClienteCiNit, ClienteRazonSocial, Total, Estado,
                 MotivoRechazo, VendedorIniciales, FechaAnulacion, MotivoAnulacion,
                 UsuarioAnulacionId, FechaCreacion, UsuarioCreacionId,
                 FechaModificacion, UsuarioModificacionId)
            OUTPUT INSERTED.VentaId
            VALUES
                (@SolicitudId, @ClienteId, @ClienteCiNit, @ClienteRazonSocial, @Total, @Estado,
                 @MotivoRechazo, @VendedorIniciales, @FechaAnulacion, @MotivoAnulacion,
                 @UsuarioAnulacionId, @FechaCreacion, @UsuarioCreacionId,
                 @FechaModificacion, @UsuarioModificacionId);
            """;
        DatosVenta(comando, venta);

        venta.VentaId = Convert.ToInt32(await comando.ExecuteScalarAsync(cancellationToken));
        foreach (var detalle in venta.Detalles)
        {
            detalle.VentaId = venta.VentaId;
            await InsertarDetalleAsync(detalle, cancellationToken);
        }
        foreach (var historial in venta.Historial)
        {
            historial.VentaId = venta.VentaId;
            await InsertarHistorialAsync(historial, cancellationToken);
        }
        return venta.VentaId;
    }

    public async Task<bool> ActualizarEstadoAsync(
        Venta venta,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(venta);
        var cambio = venta.Historial.LastOrDefault(item => item.HistorialEstadoVentaId == 0)
            ?? throw new InvalidOperationException("La venta no contiene una transición pendiente.");
        if (!cambio.EstadoAnterior.HasValue)
            throw new InvalidOperationException("El historial inicial se guarda al crear la venta.");

        await using var comando = _sesion.CrearComando();
        comando.CommandText = """
            UPDATE dbo.Venta
            SET Estado = @Estado,
                MotivoRechazo = @MotivoRechazo,
                FechaAnulacion = @FechaAnulacion,
                MotivoAnulacion = @MotivoAnulacion,
                UsuarioAnulacionId = @UsuarioAnulacionId,
                FechaModificacion = @FechaModificacion,
                UsuarioModificacionId = @UsuarioModificacionId
            WHERE VentaId = @VentaId AND Estado = @EstadoAnterior;
            """;
        Agregar(comando, "@VentaId", venta.VentaId, DbType.Int32);
        Agregar(comando, "@EstadoAnterior", cambio.EstadoAnterior.Value.ToString(), DbType.String, 20);
        Agregar(comando, "@Estado", venta.Estado.ToString(), DbType.String, 20);
        Agregar(comando, "@MotivoRechazo", Db(venta.MotivoRechazo), DbType.String, 250);
        Agregar(comando, "@FechaAnulacion", Db(venta.FechaAnulacion), DbType.DateTime2);
        Agregar(comando, "@MotivoAnulacion", Db(venta.MotivoAnulacion), DbType.String, 250);
        Agregar(comando, "@UsuarioAnulacionId", Db(venta.UsuarioAnulacionId), DbType.Int32);
        Agregar(comando, "@FechaModificacion", Db(venta.FechaModificacion), DbType.DateTime2);
        Agregar(comando, "@UsuarioModificacionId", Db(venta.UsuarioModificacionId), DbType.Int32);

        if (await comando.ExecuteNonQueryAsync(cancellationToken) != 1)
            return false;

        cambio.VentaId = venta.VentaId;
        await InsertarHistorialAsync(cambio, cancellationToken);
        return true;
    }

    public async Task<Venta?> ObtenerPorIdAsync(
        int ventaId,
        CancellationToken cancellationToken = default)
    {
        await using var conexion = _conexiones.CreateConnection();
        return await CargarAsync(
            () => conexion.CreateCommand(), "v.VentaId", ventaId, DbType.Int32, false, cancellationToken);
    }

    public async Task<Venta?> ObtenerPorSolicitudIdAsync(
        Guid solicitudId,
        CancellationToken cancellationToken = default)
    {
        await using var conexion = _conexiones.CreateConnection();
        return await CargarAsync(
            () => conexion.CreateCommand(), "v.SolicitudId", solicitudId, DbType.Guid, false, cancellationToken);
    }

    public async Task<Venta?> ObtenerPorSolicitudIdParaCrearAsync(
        Guid solicitudId,
        CancellationToken cancellationToken = default)
    {
        // Bloqueo lógico transaccional: funciona entre procesos/réplicas y cubre también la ausencia
        // de la fila, que un UPDLOCK por sí solo no protegería con READ COMMITTED.
        await using (var comando = _sesion.CrearComando())
        {
            comando.CommandText = """
                DECLARE @resultado int;
                EXEC @resultado = sys.sp_getapplock
                    @Resource = @Recurso,
                    @LockMode = 'Exclusive',
                    @LockOwner = 'Transaction',
                    @LockTimeout = 15000;
                IF @resultado < 0
                    THROW 50001, 'No se pudo serializar la solicitud de venta.', 1;
                """;
            Agregar(comando, "@Recurso", $"venta-solicitud:{solicitudId:D}", DbType.String, 100);
            await comando.ExecuteNonQueryAsync(cancellationToken);
        }

        return await CargarAsync(
            () => _sesion.CrearComando(),
            "v.SolicitudId",
            solicitudId,
            DbType.Guid,
            false,
            cancellationToken);
    }

    public async Task<IReadOnlyList<VentaResumen>> ListarAsync(
        FiltroVentas filtro,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filtro);
        var ventas = new List<VentaResumen>();
        await using var conexion = _conexiones.CreateConnection();
        await using var comando = conexion.CreateCommand();
        var consulta = """
            SELECT v.VentaId, v.FechaCreacion, v.ClienteId, v.ClienteCiNit,
                   v.ClienteRazonSocial, v.Total, v.Estado, v.VendedorIniciales
            FROM dbo.Venta v
            WHERE 1 = 1
            """;

        if (filtro.Desde.HasValue)
        {
            // Días de Bolivia (UTC−4) convertidos a UTC, que es como se guarda FechaCreacion.
            consulta += " AND v.FechaCreacion >= @Desde";
            Agregar(comando, "@Desde", HoraBolivia.InicioDelDiaUtc(filtro.Desde.Value), DbType.DateTime2);
        }
        if (filtro.Hasta.HasValue)
        {
            consulta += " AND v.FechaCreacion < @HastaExclusivo";
            Agregar(comando, "@HastaExclusivo", HoraBolivia.InicioDelDiaUtc(filtro.Hasta.Value.AddDays(1)), DbType.DateTime2);
        }
        if (filtro.Estado.HasValue)
        {
            consulta += " AND v.Estado = @Estado";
            Agregar(comando, "@Estado", filtro.Estado.Value.ToString(), DbType.String, 20);
        }

        var columnaOrden = filtro.Orden switch
        {
            OrdenVentas.Total => "v.Total",
            OrdenVentas.Cliente => "v.ClienteRazonSocial",
            _ => "v.FechaCreacion"
        };
        var direccion = filtro.Descendente ? "DESC" : "ASC";
        comando.CommandText = consulta + $" ORDER BY {columnaOrden} {direccion}, v.VentaId {direccion};";

        await using var lector = await comando.ExecuteReaderAsync(cancellationToken);
        while (await lector.ReadAsync(cancellationToken))
        {
            ventas.Add(new VentaResumen(
                lector.GetInt32(lector.GetOrdinal("VentaId")),
                FechaUtc(lector, "FechaCreacion"),
                lector.GetInt32(lector.GetOrdinal("ClienteId")),
                lector.GetString(lector.GetOrdinal("ClienteCiNit")),
                lector.GetString(lector.GetOrdinal("ClienteRazonSocial")),
                lector.GetDecimal(lector.GetOrdinal("Total")),
                lector.GetString(lector.GetOrdinal("Estado")),
                lector.GetString(lector.GetOrdinal("VendedorIniciales"))));
        }
        return ventas;
    }

    public Task<Venta?> ObtenerPorIdParaActualizarAsync(
        int ventaId,
        CancellationToken cancellationToken = default) =>
        CargarAsync(
            () => _sesion.CrearComando(), "v.VentaId", ventaId, DbType.Int32, true, cancellationToken);

    private static async Task<Venta?> CargarAsync(
        Func<DbCommand> crearComando,
        string columna,
        object valor,
        DbType tipo,
        bool bloquear,
        CancellationToken cancellationToken)
    {
        int id;
        Guid solicitudId;
        int clienteId;
        string ciNit;
        string razonSocial;
        decimal total;
        EstadoVenta estado;
        string? motivoRechazo;
        string iniciales;
        DateTime? fechaAnulacion;
        string? motivoAnulacion;
        int? usuarioAnulacionId;
        DateTime fechaCreacion;
        int usuarioCreacionId;
        DateTime? fechaModificacion;
        int? usuarioModificacionId;

        await using (var comando = crearComando())
        {
            var bloqueo = bloquear ? " WITH (UPDLOCK, ROWLOCK)" : string.Empty;
            comando.CommandText = $"""
                SELECT v.VentaId, v.SolicitudId, v.ClienteId, v.ClienteCiNit,
                       v.ClienteRazonSocial, v.Total, v.Estado, v.MotivoRechazo,
                       v.VendedorIniciales, v.FechaAnulacion, v.MotivoAnulacion,
                       v.UsuarioAnulacionId, v.FechaCreacion, v.UsuarioCreacionId,
                       v.FechaModificacion, v.UsuarioModificacionId
                FROM dbo.Venta v{bloqueo}
                WHERE {columna} = @Valor;
                """;
            Agregar(comando, "@Valor", valor, tipo);
            await using var lector = await comando.ExecuteReaderAsync(cancellationToken);
            if (!await lector.ReadAsync(cancellationToken))
                return null;

            id = lector.GetInt32(lector.GetOrdinal("VentaId"));
            solicitudId = lector.GetGuid(lector.GetOrdinal("SolicitudId"));
            clienteId = lector.GetInt32(lector.GetOrdinal("ClienteId"));
            ciNit = lector.GetString(lector.GetOrdinal("ClienteCiNit"));
            razonSocial = lector.GetString(lector.GetOrdinal("ClienteRazonSocial"));
            total = lector.GetDecimal(lector.GetOrdinal("Total"));
            estado = Enum.Parse<EstadoVenta>(lector.GetString(lector.GetOrdinal("Estado")));
            motivoRechazo = TextoNulo(lector, "MotivoRechazo");
            iniciales = lector.GetString(lector.GetOrdinal("VendedorIniciales"));
            fechaAnulacion = FechaNulaUtc(lector, "FechaAnulacion");
            motivoAnulacion = TextoNulo(lector, "MotivoAnulacion");
            usuarioAnulacionId = EnteroNulo(lector, "UsuarioAnulacionId");
            fechaCreacion = FechaUtc(lector, "FechaCreacion");
            usuarioCreacionId = lector.GetInt32(lector.GetOrdinal("UsuarioCreacionId"));
            fechaModificacion = FechaNulaUtc(lector, "FechaModificacion");
            usuarioModificacionId = EnteroNulo(lector, "UsuarioModificacionId");
        }

        var detalles = await LeerDetallesAsync(crearComando, id, cancellationToken);
        var historial = await LeerHistorialAsync(crearComando, id, cancellationToken);
        return Venta.Rehidratar(id, solicitudId, clienteId, ciNit, razonSocial, total, estado,
            motivoRechazo, iniciales, fechaAnulacion, motivoAnulacion, usuarioAnulacionId,
            fechaCreacion, usuarioCreacionId, fechaModificacion, usuarioModificacionId,
            detalles, historial);
    }

    private async Task InsertarDetalleAsync(DetalleVenta detalle, CancellationToken cancellationToken)
    {
        await using var comando = _sesion.CrearComando();
        comando.CommandText = """
            INSERT INTO dbo.DetalleVenta
                (VentaId, ProductoId, ProductoNombre, Cantidad, PrecioUnitario, CostoUnitario)
            OUTPUT INSERTED.DetalleVentaId
            VALUES
                (@VentaId, @ProductoId, @ProductoNombre, @Cantidad, @PrecioUnitario, @CostoUnitario);
            """;
        Agregar(comando, "@VentaId", detalle.VentaId, DbType.Int32);
        Agregar(comando, "@ProductoId", detalle.ProductoId, DbType.AnsiStringFixedLength, 24);
        Agregar(comando, "@ProductoNombre", detalle.ProductoNombre, DbType.String, 200);
        Agregar(comando, "@Cantidad", detalle.Cantidad, DbType.Int32);
        Agregar(comando, "@PrecioUnitario", detalle.PrecioUnitario, DbType.Decimal);
        Agregar(comando, "@CostoUnitario", detalle.CostoUnitario, DbType.Decimal);
        detalle.DetalleVentaId = Convert.ToInt32(await comando.ExecuteScalarAsync(cancellationToken));
    }

    private async Task InsertarHistorialAsync(
        HistorialEstadoVenta historial,
        CancellationToken cancellationToken)
    {
        await using var comando = _sesion.CrearComando();
        comando.CommandText = """
            INSERT INTO dbo.HistorialEstadoVenta
                (VentaId, EstadoAnterior, EstadoNuevo, Motivo, UsuarioId, Fecha, MessageId)
            OUTPUT INSERTED.HistorialEstadoVentaId
            VALUES
                (@VentaId, @EstadoAnterior, @EstadoNuevo, @Motivo, @UsuarioId, @Fecha, @MessageId);
            """;
        Agregar(comando, "@VentaId", historial.VentaId, DbType.Int32);
        Agregar(comando, "@EstadoAnterior", Db(historial.EstadoAnterior?.ToString()), DbType.String, 20);
        Agregar(comando, "@EstadoNuevo", historial.EstadoNuevo.ToString(), DbType.String, 20);
        Agregar(comando, "@Motivo", Db(historial.Motivo), DbType.String, 250);
        Agregar(comando, "@UsuarioId", historial.UsuarioId, DbType.Int32);
        Agregar(comando, "@Fecha", historial.Fecha, DbType.DateTime2);
        Agregar(comando, "@MessageId", Db(historial.MessageId), DbType.Guid);
        historial.HistorialEstadoVentaId =
            Convert.ToInt32(await comando.ExecuteScalarAsync(cancellationToken));
    }

    private static async Task<IReadOnlyList<DetalleVenta>> LeerDetallesAsync(
        Func<DbCommand> crearComando,
        int ventaId,
        CancellationToken cancellationToken)
    {
        var detalles = new List<DetalleVenta>();
        await using var comando = crearComando();
        comando.CommandText = """
            SELECT DetalleVentaId, VentaId, ProductoId, ProductoNombre,
                   Cantidad, PrecioUnitario, CostoUnitario
            FROM dbo.DetalleVenta
            WHERE VentaId = @VentaId
            ORDER BY DetalleVentaId;
            """;
        Agregar(comando, "@VentaId", ventaId, DbType.Int32);
        await using var lector = await comando.ExecuteReaderAsync(cancellationToken);
        while (await lector.ReadAsync(cancellationToken))
        {
            detalles.Add(DetalleVenta.Rehidratar(
                lector.GetInt32(lector.GetOrdinal("DetalleVentaId")),
                lector.GetInt32(lector.GetOrdinal("VentaId")),
                lector.GetString(lector.GetOrdinal("ProductoId")),
                lector.GetString(lector.GetOrdinal("ProductoNombre")),
                lector.GetInt32(lector.GetOrdinal("Cantidad")),
                lector.GetDecimal(lector.GetOrdinal("PrecioUnitario")),
                lector.GetDecimal(lector.GetOrdinal("CostoUnitario"))));
        }
        return detalles;
    }

    private static async Task<IReadOnlyList<HistorialEstadoVenta>> LeerHistorialAsync(
        Func<DbCommand> crearComando,
        int ventaId,
        CancellationToken cancellationToken)
    {
        var historial = new List<HistorialEstadoVenta>();
        await using var comando = crearComando();
        comando.CommandText = """
            SELECT HistorialEstadoVentaId, VentaId, EstadoAnterior, EstadoNuevo,
                   Motivo, UsuarioId, Fecha, MessageId
            FROM dbo.HistorialEstadoVenta
            WHERE VentaId = @VentaId
            ORDER BY HistorialEstadoVentaId;
            """;
        Agregar(comando, "@VentaId", ventaId, DbType.Int32);
        await using var lector = await comando.ExecuteReaderAsync(cancellationToken);
        while (await lector.ReadAsync(cancellationToken))
        {
            var anteriorTexto = TextoNulo(lector, "EstadoAnterior");
            var item = new HistorialEstadoVenta(
                anteriorTexto is null ? null : Enum.Parse<EstadoVenta>(anteriorTexto),
                Enum.Parse<EstadoVenta>(lector.GetString(lector.GetOrdinal("EstadoNuevo"))),
                TextoNulo(lector, "Motivo"),
                lector.GetInt32(lector.GetOrdinal("UsuarioId")),
                FechaUtc(lector, "Fecha"),
                GuidNulo(lector, "MessageId"))
            {
                HistorialEstadoVentaId = lector.GetInt32(
                    lector.GetOrdinal("HistorialEstadoVentaId")),
                VentaId = lector.GetInt32(lector.GetOrdinal("VentaId"))
            };
            historial.Add(item);
        }
        return historial;
    }

    private static void DatosVenta(DbCommand comando, Venta venta)
    {
        Agregar(comando, "@SolicitudId", venta.SolicitudId, DbType.Guid);
        Agregar(comando, "@ClienteId", venta.ClienteId, DbType.Int32);
        Agregar(comando, "@ClienteCiNit", venta.ClienteCiNit, DbType.String, 20);
        Agregar(comando, "@ClienteRazonSocial", venta.ClienteRazonSocial, DbType.String, 200);
        Agregar(comando, "@Total", venta.Total, DbType.Decimal);
        Agregar(comando, "@Estado", venta.Estado.ToString(), DbType.String, 20);
        Agregar(comando, "@MotivoRechazo", Db(venta.MotivoRechazo), DbType.String, 250);
        Agregar(comando, "@VendedorIniciales", venta.VendedorIniciales, DbType.String, 10);
        Agregar(comando, "@FechaAnulacion", Db(venta.FechaAnulacion), DbType.DateTime2);
        Agregar(comando, "@MotivoAnulacion", Db(venta.MotivoAnulacion), DbType.String, 250);
        Agregar(comando, "@UsuarioAnulacionId", Db(venta.UsuarioAnulacionId), DbType.Int32);
        Agregar(comando, "@FechaCreacion", venta.FechaCreacion, DbType.DateTime2);
        Agregar(comando, "@UsuarioCreacionId", venta.UsuarioCreacionId, DbType.Int32);
        Agregar(comando, "@FechaModificacion", Db(venta.FechaModificacion), DbType.DateTime2);
        Agregar(comando, "@UsuarioModificacionId", Db(venta.UsuarioModificacionId), DbType.Int32);
    }

    private static void Agregar(
        DbCommand comando,
        string nombre,
        object valor,
        DbType tipo,
        int? largo = null)
    {
        var parametro = comando.CreateParameter();
        parametro.ParameterName = nombre;
        parametro.Value = valor;
        parametro.DbType = tipo;
        if (largo.HasValue)
            parametro.Size = largo.Value;
        if (tipo == DbType.Decimal)
        {
            parametro.Precision = 12;
            parametro.Scale = 2;
        }
        comando.Parameters.Add(parametro);
    }

    private static object Db(object? valor) => valor ?? DBNull.Value;
    private static string? TextoNulo(DbDataReader lector, string columna)
    {
        var ordinal = lector.GetOrdinal(columna);
        return lector.IsDBNull(ordinal) ? null : lector.GetString(ordinal);
    }
    private static int? EnteroNulo(DbDataReader lector, string columna)
    {
        var ordinal = lector.GetOrdinal(columna);
        return lector.IsDBNull(ordinal) ? null : lector.GetInt32(ordinal);
    }
    private static Guid? GuidNulo(DbDataReader lector, string columna)
    {
        var ordinal = lector.GetOrdinal(columna);
        return lector.IsDBNull(ordinal) ? null : lector.GetGuid(ordinal);
    }
    private static DateTime FechaUtc(DbDataReader lector, string columna) =>
        DateTime.SpecifyKind(lector.GetDateTime(lector.GetOrdinal(columna)), DateTimeKind.Utc);
    private static DateTime? FechaNulaUtc(DbDataReader lector, string columna)
    {
        var ordinal = lector.GetOrdinal(columna);
        return lector.IsDBNull(ordinal)
            ? null
            : DateTime.SpecifyKind(lector.GetDateTime(ordinal), DateTimeKind.Utc);
    }
}
