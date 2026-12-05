using System.Data.Common;
using Libreria.Servicio.Clientes.Application.Models;
using Libreria.Servicio.Clientes.Application.Ports.Secondary;
using Libreria.Servicio.Clientes.Domain;
using Libreria.Servicio.Clientes.Infrastructure.Connection;
using MySqlConnector;

namespace Libreria.Servicio.Clientes.Infrastructure.Repositories;

public class ClienteRepository : IClienteRepository
{
    private const string CiNitConstraint = "UQ_Cliente_CiNit";

    private const string ClientColumns = @"
            ClienteId, CiNit, RazonSocial, Correo, Estado,
            FechaCreacion, UsuarioCreacionId, FechaModificacion, UsuarioModificacionId";

    private static readonly Dictionary<OrdenClientes, string> SortColumns = new()
    {
        [OrdenClientes.CiNit] = "CiNit",
        [OrdenClientes.Correo] = "Correo",
        [OrdenClientes.FechaCreacion] = "FechaCreacion",
        [OrdenClientes.RazonSocial] = "RazonSocial"
    };

    private readonly IDbConnectionFactory _connectionFactory;
    private readonly IUsuarioActual _usuarioActual;

    public ClienteRepository(IDbConnectionFactory connectionFactory, IUsuarioActual usuarioActual)
    {
        _connectionFactory = connectionFactory;
        _usuarioActual = usuarioActual;
    }

    public async Task<IReadOnlyList<Cliente>> ListarAsync(FiltroClientes filtro)
    {
        await using var connection = _connectionFactory.CreateConnection();
        await using var command = connection.CreateCommand();

        command.CommandText = $@"
            SELECT {ClientColumns}
            FROM Cliente
            WHERE (@Estado IS NULL OR Estado = @Estado)
              AND (@Busqueda IS NULL
                   OR CiNit LIKE CONCAT('%', @Busqueda, '%')
                   OR RazonSocial LIKE CONCAT('%', @Busqueda, '%')
                   OR Correo LIKE CONCAT('%', @Busqueda, '%'))
            ORDER BY {ResolveSortColumn(filtro.Orden)} {ResolveSortDirection(filtro.Descendente)}, ClienteId";

        AddFilterParameters(command, filtro);
        return await ReadClientsAsync(command);
    }

    public async Task<Cliente?> ObtenerPorIdAsync(int id)
    {
        await using var connection = _connectionFactory.CreateConnection();
        await using var command = connection.CreateCommand();

        command.CommandText = $@"
            SELECT {ClientColumns}
            FROM Cliente
            WHERE ClienteId = @ClienteId";

        AddParameter(command, "@ClienteId", id);
        return (await ReadClientsAsync(command)).SingleOrDefault();
    }

    public async Task CrearAsync(Cliente cliente)
    {
        var usuarioId = RequireUserId();
        await using var connection = _connectionFactory.CreateConnection();
        await using var command = connection.CreateCommand();

        command.CommandText = @"
            INSERT INTO Cliente
                (CiNit, RazonSocial, Correo, Estado, FechaCreacion, UsuarioCreacionId)
            VALUES
                (@CiNit, @RazonSocial, @Correo, 1, NOW(6), @UsuarioCreacionId);
            SELECT LAST_INSERT_ID();";

        AddClientDataParameters(command, cliente);
        AddParameter(command, "@UsuarioCreacionId", usuarioId);

        var clienteId = await ExecuteWriteAsync(() => command.ExecuteScalarAsync());

        cliente.ClienteId = Convert.ToInt32(clienteId);
        cliente.Estado = true;
        cliente.UsuarioCreacionId = usuarioId;
    }

    public async Task<bool> ActualizarAsync(Cliente cliente)
    {
        var usuarioId = RequireUserId();
        await using var connection = _connectionFactory.CreateConnection();
        await using var command = connection.CreateCommand();

        command.CommandText = @"
            UPDATE Cliente
            SET CiNit = @CiNit,
                RazonSocial = @RazonSocial,
                Correo = @Correo,
                FechaModificacion = NOW(6),
                UsuarioModificacionId = @UsuarioModificacionId
            WHERE ClienteId = @ClienteId
              AND Estado = 1";

        AddClientDataParameters(command, cliente);
        AddParameter(command, "@UsuarioModificacionId", usuarioId);
        AddParameter(command, "@ClienteId", cliente.ClienteId);

        return await ExecuteWriteAsync(() => command.ExecuteNonQueryAsync()) > 0;
    }

    public async Task<bool> CambiarEstadoAsync(int id, bool nuevoEstado)
    {
        var usuarioId = RequireUserId();
        await using var connection = _connectionFactory.CreateConnection();
        await using var command = connection.CreateCommand();

        command.CommandText = @"
            UPDATE Cliente
            SET Estado = @Estado,
                FechaModificacion = NOW(6),
                UsuarioModificacionId = @UsuarioModificacionId
            WHERE ClienteId = @ClienteId";

        AddParameter(command, "@Estado", nuevoEstado);
        AddParameter(command, "@UsuarioModificacionId", usuarioId);
        AddParameter(command, "@ClienteId", id);

        return await command.ExecuteNonQueryAsync() > 0;
    }

    public async Task<bool> ExisteValorAsync(string columna, string valor, int? excluirId = null)
    {
        ValidateUniqueColumn(columna);

        await using var connection = _connectionFactory.CreateConnection();
        await using var command = connection.CreateCommand();

        command.CommandText = @"
            SELECT COUNT(1)
            FROM Cliente
            WHERE CiNit = @Valor
              AND (@ExcluirId IS NULL OR ClienteId <> @ExcluirId)";

        AddParameter(command, "@Valor", Texto.Normalizar(valor));
        AddParameter(command, "@ExcluirId", FormatNullableInt(excluirId));

        return Convert.ToInt64(await command.ExecuteScalarAsync()) > 0;
    }

    private int RequireUserId() =>
        _usuarioActual.UsuarioId is int id && id > 0
            ? id
            : throw new InvalidOperationException("No existe un usuario válido para registrar la auditoría.");

    private static void ValidateUniqueColumn(string columna)
    {
        if (columna != IClienteRepository.ColumnaCiNit)
        {
            throw new ArgumentException("La columna indicada no es válida.", nameof(columna));
        }
    }

    private static async Task<T> ExecuteWriteAsync<T>(Func<Task<T>> writeOperation)
    {
        try
        {
            return await writeOperation();
        }
        catch (MySqlException error) when (IsDuplicateCiNit(error))
        {
            throw new ValorDuplicadoException(IClienteRepository.ColumnaCiNit, error);
        }
    }

    private static bool IsDuplicateCiNit(MySqlException error) =>
        error.ErrorCode == MySqlErrorCode.DuplicateKeyEntry
        && error.Message.Contains(CiNitConstraint, StringComparison.OrdinalIgnoreCase);

    private static async Task<IReadOnlyList<Cliente>> ReadClientsAsync(DbCommand command)
    {
        var clients = new List<Cliente>();

        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            clients.Add(MapClient(reader));
        }

        return clients;
    }

    private static Cliente MapClient(DbDataReader reader) => new()
    {
        ClienteId = ReadRequiredInt(reader, "ClienteId"),
        CiNit = reader.GetString(reader.GetOrdinal("CiNit")),
        RazonSocial = reader.GetString(reader.GetOrdinal("RazonSocial")),
        Correo = ReadNullableString(reader, "Correo"),
        Estado = Convert.ToBoolean(reader.GetValue(reader.GetOrdinal("Estado"))),
        FechaCreacion = reader.GetDateTime(reader.GetOrdinal("FechaCreacion")),
        UsuarioCreacionId = ReadRequiredInt(reader, "UsuarioCreacionId"),
        FechaModificacion = ReadNullableDateTime(reader, "FechaModificacion"),
        UsuarioModificacionId = ReadNullableInt(reader, "UsuarioModificacionId")
    };

    private static int ReadRequiredInt(DbDataReader reader, string column) =>
        reader.GetInt32(reader.GetOrdinal(column));

    private static int? ReadNullableInt(DbDataReader reader, string column)
    {
        var ordinal = reader.GetOrdinal(column);
        return reader.IsDBNull(ordinal) ? null : reader.GetInt32(ordinal);
    }

    private static DateTime? ReadNullableDateTime(DbDataReader reader, string column)
    {
        var ordinal = reader.GetOrdinal(column);
        return reader.IsDBNull(ordinal) ? null : reader.GetDateTime(ordinal);
    }

    private static string? ReadNullableString(DbDataReader reader, string column)
    {
        var ordinal = reader.GetOrdinal(column);
        return reader.IsDBNull(ordinal) ? null : reader.GetString(ordinal);
    }

    private static string ResolveSortColumn(OrdenClientes orden) =>
        SortColumns.GetValueOrDefault(orden, "RazonSocial");

    private static string ResolveSortDirection(bool descendente) =>
        descendente ? "DESC" : "ASC";

    private static void AddFilterParameters(DbCommand command, FiltroClientes filtro)
    {
        AddParameter(command, "@Estado", FormatNullableBool(filtro.Estado));
        AddParameter(command, "@Busqueda", FormatSearchText(filtro.Busqueda));
    }

    private static object FormatNullableBool(bool? value) =>
        value.HasValue ? value.Value : DBNull.Value;

    private static object FormatNullableInt(int? value) =>
        value.HasValue ? value.Value : DBNull.Value;

    private static object FormatSearchText(string? search) =>
        string.IsNullOrWhiteSpace(search) ? DBNull.Value : EscapeLike(search.Trim());

    private static string EscapeLike(string text) =>
        text.Replace(@"\", @"\\").Replace("%", @"\%").Replace("_", @"\_");

    private static void AddClientDataParameters(DbCommand command, Cliente cliente)
    {
        AddParameter(command, "@CiNit", cliente.CiNit);
        AddParameter(command, "@RazonSocial", cliente.RazonSocial);
        AddParameter(command, "@Correo", (object?)cliente.Correo ?? DBNull.Value);
    }

    private static void AddParameter(DbCommand command, string name, object value)
    {
        var parameter = command.CreateParameter();
        parameter.ParameterName = name;
        parameter.Value = value;
        command.Parameters.Add(parameter);
    }
}
