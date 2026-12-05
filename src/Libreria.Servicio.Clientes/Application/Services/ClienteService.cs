using Libreria.Servicio.Clientes.Application.Factories;
using Libreria.Servicio.Clientes.Application.Models;
using Libreria.Servicio.Clientes.Application.Ports.Primary;
using Libreria.Servicio.Clientes.Application.Ports.Secondary;
using Libreria.Servicio.Clientes.Application.Validators;
using Libreria.Servicio.Clientes.Domain;

namespace Libreria.Servicio.Clientes.Application.Services;

public class ClienteService : IClienteService
{
    public const string MensajeNoEncontrado = "El cliente no existe.";
    public const string MensajeInactivo = "El cliente está inactivo. Reactívelo antes de editarlo.";
    public const string MensajeIdInvalido = "El identificador del cliente no es válido.";
    public const string MensajeUsuarioNoIdentificado = "No se pudo identificar al usuario que realiza la operación.";

    private readonly IClienteRepository _repositorio;
    private readonly ClienteValidator _validador;
    private readonly IUsuarioActual _usuarioActual;

    public ClienteService(
        ClienteRepositoryFactory fabrica,
        ClienteValidator validador,
        IUsuarioActual usuarioActual)
    {
        _repositorio = fabrica.CrearRepositorio();
        _validador = validador;
        _usuarioActual = usuarioActual;
    }

    public async Task<IReadOnlyList<ClienteDetalle>> ListarAsync(FiltroClientes filtro)
    {
        ArgumentNullException.ThrowIfNull(filtro);

        var clientes = await _repositorio.ListarAsync(filtro);
        return clientes.Select(ClienteDetalle.Desde).ToList();
    }

    public async Task<Result<ClienteDetalle>> ObtenerAsync(int id)
    {
        var idValidation = ValidateId(id);
        if (!idValidation.EsExito)
        {
            return Result<ClienteDetalle>.Fallo(idValidation);
        }

        return await LoadDetailAsync(id);
    }

    public async Task<Result<ClienteDetalle>> RegistrarAsync(ClienteInput input)
    {
        ArgumentNullException.ThrowIfNull(input);

        var userValidation = ValidateCurrentUser();
        if (!userValidation.EsExito)
        {
            return Result<ClienteDetalle>.Fallo(userValidation);
        }

        _validador.Normalizar(input);
        var inputValidation = await _validador.ValidarAsync(input);
        if (!inputValidation.EsExito)
        {
            return Result<ClienteDetalle>.Fallo(inputValidation);
        }

        return await CreateAndReloadAsync(input);
    }

    public async Task<Result<ClienteDetalle>> ActualizarAsync(int id, ClienteInput input)
    {
        ArgumentNullException.ThrowIfNull(input);

        var guard = ValidateWriteOperation(id);
        if (!guard.EsExito)
        {
            return Result<ClienteDetalle>.Fallo(guard);
        }

        return await LoadAndApplyUpdateAsync(id, input);
    }

    public async Task<Result> CambiarEstadoAsync(int id, bool activo)
    {
        var guard = ValidateWriteOperation(id);
        if (!guard.EsExito)
        {
            return guard;
        }

        var changed = await _repositorio.CambiarEstadoAsync(id, activo);
        return changed
            ? Result.Exito()
            : Result.NoEncontrado(MensajeNoEncontrado);
    }

    private Result ValidateWriteOperation(int id)
    {
        var idValidation = ValidateId(id);
        if (!idValidation.EsExito)
        {
            return idValidation;
        }

        return ValidateCurrentUser();
    }

    private static Result ValidateId(int id) =>
        id > 0
            ? Result.Exito()
            : Result.Validacion(nameof(id), MensajeIdInvalido);

    private Result ValidateCurrentUser() =>
        IsValidUserId(_usuarioActual.UsuarioId)
            ? Result.Exito()
            : Result.Validacion(nameof(IUsuarioActual.UsuarioId), MensajeUsuarioNoIdentificado);

    private static bool IsValidUserId(int? usuarioId) =>
        usuarioId is int id && id > 0;

    private async Task<Result<ClienteDetalle>> LoadDetailAsync(int id)
    {
        var cliente = await _repositorio.ObtenerPorIdAsync(id);
        return cliente is null
            ? Result<ClienteDetalle>.Fallo(Result.NoEncontrado(MensajeNoEncontrado))
            : ClienteDetalle.Desde(cliente);
    }

    private async Task<Result<ClienteDetalle>> CreateAndReloadAsync(ClienteInput input)
    {
        var cliente = new Cliente
        {
            CiNit = input.CiNit,
            RazonSocial = input.RazonSocial,
            Correo = input.Correo,
            Estado = true
        };

        try
        {
            await _repositorio.CrearAsync(cliente);
            return await LoadDetailAsync(cliente.ClienteId);
        }
        catch (ValorDuplicadoException)
        {
            return DuplicateCiNit();
        }
    }

    private async Task<Result<ClienteDetalle>> LoadAndApplyUpdateAsync(int id, ClienteInput input)
    {
        var activeClient = await LoadActiveClientAsync(id);
        if (!activeClient.EsExito)
        {
            return Result<ClienteDetalle>.Fallo(activeClient);
        }

        _validador.Normalizar(input);
        var validation = await _validador.ValidarAsync(input, id);
        if (!validation.EsExito)
        {
            return Result<ClienteDetalle>.Fallo(validation);
        }

        return await SaveUpdatedClientAsync(activeClient.Valor!, input);
    }

    private async Task<Result<Cliente>> LoadActiveClientAsync(int id)
    {
        var cliente = await _repositorio.ObtenerPorIdAsync(id);
        if (cliente is null)
        {
            return Result<Cliente>.Fallo(Result.NoEncontrado(MensajeNoEncontrado));
        }

        if (!cliente.Estado)
        {
            return Result<Cliente>.Fallo(Result.Conflicto(string.Empty, MensajeInactivo));
        }

        return cliente;
    }

    private async Task<Result<ClienteDetalle>> SaveUpdatedClientAsync(Cliente cliente, ClienteInput input)
    {
        cliente.CiNit = input.CiNit;
        cliente.RazonSocial = input.RazonSocial;
        cliente.Correo = input.Correo;

        try
        {
            var updated = await _repositorio.ActualizarAsync(cliente);
            return updated
                ? await LoadDetailAsync(cliente.ClienteId)
                : Result<ClienteDetalle>.Fallo(Result.NoEncontrado(MensajeNoEncontrado));
        }
        catch (ValorDuplicadoException)
        {
            return DuplicateCiNit();
        }
    }

    private static Result<ClienteDetalle> DuplicateCiNit() =>
        Result<ClienteDetalle>.Fallo(
            Result.Conflicto(ClienteValidator.CampoCiNit, ClienteValidator.MensajeCiNitDuplicado));
}
