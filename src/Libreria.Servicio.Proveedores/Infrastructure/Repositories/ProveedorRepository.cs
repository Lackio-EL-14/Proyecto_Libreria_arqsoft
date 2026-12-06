using System.Data.Common;
using Libreria.Servicio.Proveedores.Application.Models;
using Libreria.Servicio.Proveedores.Application.Ports.Secondary;
using Libreria.Servicio.Proveedores.Domain;
using Libreria.Servicio.Proveedores.Infrastructure.Connection;
using Microsoft.Data.SqlClient;

namespace Libreria.Servicio.Proveedores.Infrastructure.Repositories;

public sealed class ProveedorRepository : IProveedorRepository
{
    private const string ProviderColumns = @"p.ProveedorId, p.Nit, p.RazonSocial, p.Telefono, p.Correo,
        p.Estado, p.FechaCreacion, p.UsuarioCreacionId, p.FechaModificacion, p.UsuarioModificacionId,
        c.ContactoProveedorId, c.Nombre AS ContactoNombre, c.Cargo AS ContactoCargo,
        c.Telefono AS ContactoTelefono, c.Correo AS ContactoCorreo,
        c.FechaCreacion AS ContactoFechaCreacion, c.UsuarioCreacionId AS ContactoUsuarioCreacionId,
        c.FechaModificacion AS ContactoFechaModificacion, c.UsuarioModificacionId AS ContactoUsuarioModificacionId";

    private static readonly Dictionary<OrdenProveedores, string> SortColumns = new()
    {
        [OrdenProveedores.Nit] = "p.Nit",
        [OrdenProveedores.Correo] = "p.Correo",
        [OrdenProveedores.FechaCreacion] = "p.FechaCreacion",
        [OrdenProveedores.RazonSocial] = "p.RazonSocial"
    };

    private readonly IDbConnectionFactory _conexiones;
    private readonly IUsuarioActual _usuario;

    public ProveedorRepository(IDbConnectionFactory conexiones, IUsuarioActual usuario)
    {
        _conexiones = conexiones;
        _usuario = usuario;
    }

    public async Task<IReadOnlyList<Proveedor>> ListarAsync(FiltroProveedores filtro)
    {
        await using var cn = _conexiones.CreateConnection();
        await using var cmd = cn.CreateCommand();
        cmd.CommandText = $@"SELECT {ProviderColumns}
            FROM dbo.Proveedor p
            LEFT JOIN dbo.ContactoProveedor c ON c.ProveedorId=p.ProveedorId AND c.EsPrincipal=1
            WHERE (@Estado IS NULL OR p.Estado=@Estado)
              AND (@Busqueda IS NULL OR p.Nit LIKE '%' + @Busqueda + '%' OR p.RazonSocial LIKE '%' + @Busqueda + '%'
                   OR p.Correo LIKE '%' + @Busqueda + '%' OR c.Nombre LIKE '%' + @Busqueda + '%')
            ORDER BY {ResolveSortColumn(filtro.Orden)} {ResolveSortDirection(filtro.Descendente)}, p.ProveedorId";
        AddFilterParameters(cmd, filtro);
        return await ReadProvidersAsync(cmd);
    }

    public async Task<Proveedor?> ObtenerPorIdAsync(int id)
    {
        await using var cn = _conexiones.CreateConnection();
        await using var cmd = cn.CreateCommand();
        cmd.CommandText = $@"SELECT {ProviderColumns}
            FROM dbo.Proveedor p
            LEFT JOIN dbo.ContactoProveedor c ON c.ProveedorId=p.ProveedorId AND c.EsPrincipal=1
            WHERE p.ProveedorId=@ProveedorId";
        AddParameter(cmd, "@ProveedorId", id);
        return (await ReadProvidersAsync(cmd)).SingleOrDefault();
    }

    public async Task CrearAsync(Proveedor proveedor)
    {
        var usuarioId = RequireUserId();
        await using var cn = _conexiones.CreateConnection();
        await using var tx = await cn.BeginTransactionAsync();
        try
        {
            await InsertProviderAndContactAsync(cn, tx, proveedor, usuarioId);
            await tx.CommitAsync();
        }
        catch (SqlException ex) when (IsDuplicateNit(ex))
        {
            await tx.RollbackAsync();
            throw new ValorDuplicadoException(IProveedorRepository.ColumnaNit, ex);
        }
        catch
        {
            await tx.RollbackAsync();
            throw;
        }
    }

    public async Task<bool> ActualizarAsync(Proveedor proveedor)
    {
        var usuarioId = RequireUserId();
        await using var cn = _conexiones.CreateConnection();
        await using var tx = await cn.BeginTransactionAsync();
        try
        {
            return await UpdateProviderAndContactAsync(cn, tx, proveedor, usuarioId);
        }
        catch (SqlException ex) when (IsDuplicateNit(ex))
        {
            await tx.RollbackAsync();
            throw new ValorDuplicadoException(IProveedorRepository.ColumnaNit, ex);
        }
        catch
        {
            await tx.RollbackAsync();
            throw;
        }
    }

    public async Task<bool> CambiarEstadoAsync(int id, bool nuevoEstado)
    {
        var usuarioId = RequireUserId();
        await using var cn = _conexiones.CreateConnection();
        await using var cmd = cn.CreateCommand();
        cmd.CommandText = @"UPDATE dbo.Proveedor SET Estado=@Estado,FechaModificacion=SYSUTCDATETIME(),
            UsuarioModificacionId=@Usuario WHERE ProveedorId=@ProveedorId";
        AddParameter(cmd, "@Estado", nuevoEstado);
        AddParameter(cmd, "@Usuario", usuarioId);
        AddParameter(cmd, "@ProveedorId", id);
        return await cmd.ExecuteNonQueryAsync() > 0;
    }

    public async Task<bool> ExisteValorAsync(string columna, string valor, int? excluirId = null)
    {
        ValidateUniqueColumn(columna);
        await using var cn = _conexiones.CreateConnection();
        await using var cmd = cn.CreateCommand();
        cmd.CommandText = @"SELECT COUNT(1) FROM dbo.Proveedor
            WHERE Nit=@Valor AND (@Excluir IS NULL OR ProveedorId<>@Excluir)";
        AddParameter(cmd, "@Valor", Texto.Normalizar(valor));
        AddParameter(cmd, "@Excluir", FormatNullableInt(excluirId));
        return Convert.ToInt32(await cmd.ExecuteScalarAsync()) > 0;
    }

    private static async Task InsertProviderAndContactAsync(
        DbConnection cn,
        DbTransaction tx,
        Proveedor proveedor,
        int usuarioId)
    {
        await using var cmd = cn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = @"INSERT dbo.Proveedor
            (Nit,RazonSocial,Telefono,Correo,Estado,FechaCreacion,UsuarioCreacionId)
            OUTPUT INSERTED.ProveedorId
            VALUES(@Nit,@RazonSocial,@Telefono,@Correo,1,SYSUTCDATETIME(),@Usuario);";
        AddProviderDataParameters(cmd, proveedor);
        AddParameter(cmd, "@Usuario", usuarioId);
        proveedor.ProveedorId = Convert.ToInt32(await cmd.ExecuteScalarAsync());
        proveedor.UsuarioCreacionId = usuarioId;
        await SaveContactAsync(cn, tx, proveedor, usuarioId);
    }

    private static async Task<bool> UpdateProviderAndContactAsync(
        DbConnection cn,
        DbTransaction tx,
        Proveedor proveedor,
        int usuarioId)
    {
        await using var cmd = cn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = @"UPDATE dbo.Proveedor SET Nit=@Nit,RazonSocial=@RazonSocial,Telefono=@Telefono,
            Correo=@Correo,FechaModificacion=SYSUTCDATETIME(),UsuarioModificacionId=@Usuario
            WHERE ProveedorId=@ProveedorId AND Estado=1";
        AddProviderDataParameters(cmd, proveedor);
        AddParameter(cmd, "@ProveedorId", proveedor.ProveedorId);
        AddParameter(cmd, "@Usuario", usuarioId);
        if (await cmd.ExecuteNonQueryAsync() == 0)
        {
            await tx.RollbackAsync();
            return false;
        }

        await SaveContactAsync(cn, tx, proveedor, usuarioId);
        await tx.CommitAsync();
        return true;
    }

    private static async Task SaveContactAsync(
        DbConnection cn,
        DbTransaction tx,
        Proveedor proveedor,
        int usuarioId)
    {
        var contacto = proveedor.ContactoPrincipal
            ?? throw new InvalidOperationException("Falta el contacto principal.");
        await using var cmd = cn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = @"IF EXISTS(SELECT 1 FROM dbo.ContactoProveedor WHERE ProveedorId=@ProveedorId AND EsPrincipal=1)
            UPDATE dbo.ContactoProveedor SET Nombre=@Nombre,Cargo=@Cargo,Telefono=@Telefono,Correo=@Correo,
                FechaModificacion=SYSUTCDATETIME(),UsuarioModificacionId=@Usuario
            WHERE ProveedorId=@ProveedorId AND EsPrincipal=1;
            ELSE INSERT dbo.ContactoProveedor(ProveedorId,Nombre,Cargo,Telefono,Correo,EsPrincipal,FechaCreacion,UsuarioCreacionId)
            VALUES(@ProveedorId,@Nombre,@Cargo,@Telefono,@Correo,1,SYSUTCDATETIME(),@Usuario);";
        AddParameter(cmd, "@ProveedorId", proveedor.ProveedorId);
        AddParameter(cmd, "@Usuario", usuarioId);
        AddParameter(cmd, "@Nombre", contacto.Nombre);
        AddParameter(cmd, "@Cargo", (object?)contacto.Cargo ?? DBNull.Value);
        AddParameter(cmd, "@Telefono", (object?)contacto.Telefono ?? DBNull.Value);
        AddParameter(cmd, "@Correo", (object?)contacto.Correo ?? DBNull.Value);
        await cmd.ExecuteNonQueryAsync();
    }

    private static async Task<IReadOnlyList<Proveedor>> ReadProvidersAsync(DbCommand cmd)
    {
        var providers = new List<Proveedor>();
        await using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            providers.Add(MapProvider(reader));
        }

        return providers;
    }

    private static Proveedor MapProvider(DbDataReader reader)
    {
        var proveedorId = ReadRequiredInt(reader, "ProveedorId");
        return new Proveedor
        {
            ProveedorId = proveedorId,
            Nit = reader.GetString(reader.GetOrdinal("Nit")),
            RazonSocial = reader.GetString(reader.GetOrdinal("RazonSocial")),
            Telefono = ReadNullableString(reader, "Telefono"),
            Correo = ReadNullableString(reader, "Correo"),
            Estado = reader.GetBoolean(reader.GetOrdinal("Estado")),
            FechaCreacion = reader.GetDateTime(reader.GetOrdinal("FechaCreacion")),
            UsuarioCreacionId = ReadRequiredInt(reader, "UsuarioCreacionId"),
            FechaModificacion = ReadNullableDateTime(reader, "FechaModificacion"),
            UsuarioModificacionId = ReadNullableInt(reader, "UsuarioModificacionId"),
            ContactoPrincipal = MapContactIfPresent(reader, proveedorId)
        };
    }

    private static ContactoProveedor? MapContactIfPresent(DbDataReader reader, int proveedorId)
    {
        if (reader.IsDBNull(reader.GetOrdinal("ContactoProveedorId")))
        {
            return null;
        }

        return new ContactoProveedor
        {
            ContactoProveedorId = ReadRequiredInt(reader, "ContactoProveedorId"),
            ProveedorId = proveedorId,
            Nombre = reader.GetString(reader.GetOrdinal("ContactoNombre")),
            Cargo = ReadNullableString(reader, "ContactoCargo"),
            Telefono = ReadNullableString(reader, "ContactoTelefono"),
            Correo = ReadNullableString(reader, "ContactoCorreo"),
            EsPrincipal = true,
            FechaCreacion = reader.GetDateTime(reader.GetOrdinal("ContactoFechaCreacion")),
            UsuarioCreacionId = ReadRequiredInt(reader, "ContactoUsuarioCreacionId"),
            FechaModificacion = ReadNullableDateTime(reader, "ContactoFechaModificacion"),
            UsuarioModificacionId = ReadNullableInt(reader, "ContactoUsuarioModificacionId")
        };
    }

    private int RequireUserId() =>
        _usuario.UsuarioId is int id && id > 0
            ? id
            : throw new InvalidOperationException("No existe un usuario válido para registrar la auditoría.");

    private static void ValidateUniqueColumn(string columna)
    {
        if (columna != IProveedorRepository.ColumnaNit)
        {
            throw new ArgumentException("Columna no válida.", nameof(columna));
        }
    }

    private static void AddFilterParameters(DbCommand cmd, FiltroProveedores filtro)
    {
        AddParameter(cmd, "@Estado", FormatNullableBool(filtro.Estado));
        AddParameter(cmd, "@Busqueda", FormatSearchText(filtro.Busqueda));
    }

    private static object FormatNullableBool(bool? value) =>
        value.HasValue ? value.Value : DBNull.Value;

    private static object FormatNullableInt(int? value) =>
        value.HasValue ? value.Value : DBNull.Value;

    private static object FormatSearchText(string? search) =>
        string.IsNullOrWhiteSpace(search) ? DBNull.Value : search.Trim();

    private static void AddProviderDataParameters(DbCommand cmd, Proveedor provider)
    {
        AddParameter(cmd, "@Nit", provider.Nit);
        AddParameter(cmd, "@RazonSocial", provider.RazonSocial);
        AddParameter(cmd, "@Telefono", (object?)provider.Telefono ?? DBNull.Value);
        AddParameter(cmd, "@Correo", (object?)provider.Correo ?? DBNull.Value);
    }

    private static string ResolveSortColumn(OrdenProveedores orden) =>
        SortColumns.GetValueOrDefault(orden, "p.RazonSocial");

    private static string ResolveSortDirection(bool descendente) =>
        descendente ? "DESC" : "ASC";

    private static bool IsDuplicateNit(SqlException ex) =>
        IsUniqueConstraintError(ex.Number)
        && ex.Message.Contains("UQ_Proveedor_Nit", StringComparison.OrdinalIgnoreCase);

    private static bool IsUniqueConstraintError(int errorNumber) =>
        errorNumber is 2601 or 2627;

    private static int ReadRequiredInt(DbDataReader reader, string column) =>
        reader.GetInt32(reader.GetOrdinal(column));

    private static int? ReadNullableInt(DbDataReader reader, string column)
    {
        var ordinal = reader.GetOrdinal(column);
        return reader.IsDBNull(ordinal) ? null : reader.GetInt32(ordinal);
    }

    private static string? ReadNullableString(DbDataReader reader, string column)
    {
        var ordinal = reader.GetOrdinal(column);
        return reader.IsDBNull(ordinal) ? null : reader.GetString(ordinal);
    }

    private static DateTime? ReadNullableDateTime(DbDataReader reader, string column)
    {
        var ordinal = reader.GetOrdinal(column);
        return reader.IsDBNull(ordinal) ? null : reader.GetDateTime(ordinal);
    }

    private static void AddParameter(DbCommand cmd, string name, object value)
    {
        var parameter = cmd.CreateParameter();
        parameter.ParameterName = name;
        parameter.Value = value;
        cmd.Parameters.Add(parameter);
    }
}
