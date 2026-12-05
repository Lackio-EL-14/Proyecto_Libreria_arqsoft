using Libreria.Servicio.Proveedores.Application.Factories;
using Libreria.Servicio.Proveedores.Application.Models;
using Libreria.Servicio.Proveedores.Application.Ports.Primary;
using Libreria.Servicio.Proveedores.Application.Ports.Secondary;
using Libreria.Servicio.Proveedores.Application.Validators;
using Libreria.Servicio.Proveedores.Domain;

namespace Libreria.Servicio.Proveedores.Application.Services;

public sealed class ProveedorService : IProveedorService
{
    public const string MensajeNoEncontrado = "El proveedor no existe.";
    public const string MensajeInactivo = "El proveedor está inactivo. Reactívelo antes de editarlo.";
    public const string MensajeIdInvalido = "El identificador del proveedor no es válido.";
    public const string MensajeUsuarioNoIdentificado = "No se pudo identificar al usuario que realiza la operación.";

    private readonly IProveedorRepository _repositorio;
    private readonly ProveedorValidator _validador;
    private readonly IUsuarioActual _usuarioActual;

    public ProveedorService(
        ProveedorRepositoryFactory fabrica,
        ProveedorValidator validador,
        IUsuarioActual usuarioActual)
    {
        _repositorio = fabrica.CrearRepositorio();
        _validador = validador;
        _usuarioActual = usuarioActual;
    }

    public async Task<IReadOnlyList<ProveedorDetalle>> ListarAsync(FiltroProveedores filtro)
    {
        ArgumentNullException.ThrowIfNull(filtro);
        return (await _repositorio.ListarAsync(filtro)).Select(ProveedorDetalle.Desde).ToList();
    }

    public async Task<Result<ProveedorDetalle>> ObtenerAsync(int id)
    {
        var idValidation = ValidateId(id);
        if (!idValidation.EsExito)
        {
            return Result<ProveedorDetalle>.Fallo(idValidation);
        }

        return await LoadDetailAsync(id);
    }

    public async Task<Result<ProveedorDetalle>> RegistrarAsync(ProveedorInput input)
    {
        ArgumentNullException.ThrowIfNull(input);

        var userValidation = ValidateCurrentUser();
        if (!userValidation.EsExito)
        {
            return Result<ProveedorDetalle>.Fallo(userValidation);
        }

        _validador.Normalizar(input);
        var validation = await _validador.ValidarAsync(input);
        if (!validation.EsExito)
        {
            return Result<ProveedorDetalle>.Fallo(validation);
        }

        return await CreateAndReloadAsync(input);
    }

    public async Task<Result<ProveedorDetalle>> ActualizarAsync(int id, ProveedorInput input)
    {
        ArgumentNullException.ThrowIfNull(input);

        var guard = ValidateWriteOperation(id);
        if (!guard.EsExito)
        {
            return Result<ProveedorDetalle>.Fallo(guard);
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

    private async Task<Result<ProveedorDetalle>> LoadDetailAsync(int id)
    {
        var proveedor = await _repositorio.ObtenerPorIdAsync(id);
        return proveedor is null
            ? Result<ProveedorDetalle>.Fallo(Result.NoEncontrado(MensajeNoEncontrado))
            : ProveedorDetalle.Desde(proveedor);
    }

    private async Task<Result<ProveedorDetalle>> CreateAndReloadAsync(ProveedorInput input)
    {
        var proveedor = CreateEntity(input);
        try
        {
            await _repositorio.CrearAsync(proveedor);
            return await LoadDetailAsync(proveedor.ProveedorId);
        }
        catch (ValorDuplicadoException)
        {
            return DuplicateNit();
        }
    }

    private async Task<Result<ProveedorDetalle>> LoadAndApplyUpdateAsync(int id, ProveedorInput input)
    {
        var activeProvider = await LoadActiveProviderAsync(id);
        if (!activeProvider.EsExito)
        {
            return Result<ProveedorDetalle>.Fallo(activeProvider);
        }

        _validador.Normalizar(input);
        var validation = await _validador.ValidarAsync(input, id);
        if (!validation.EsExito)
        {
            return Result<ProveedorDetalle>.Fallo(validation);
        }

        return await SaveUpdatedProviderAsync(activeProvider.Valor!, input);
    }

    private async Task<Result<Proveedor>> LoadActiveProviderAsync(int id)
    {
        var proveedor = await _repositorio.ObtenerPorIdAsync(id);
        if (proveedor is null)
        {
            return Result<Proveedor>.Fallo(Result.NoEncontrado(MensajeNoEncontrado));
        }

        if (!proveedor.Estado)
        {
            return Result<Proveedor>.Fallo(Result.Conflicto(string.Empty, MensajeInactivo));
        }

        return proveedor;
    }

    private async Task<Result<ProveedorDetalle>> SaveUpdatedProviderAsync(Proveedor proveedor, ProveedorInput input)
    {
        ApplyInputToProvider(proveedor, input);
        try
        {
            var updated = await _repositorio.ActualizarAsync(proveedor);
            return updated
                ? await LoadDetailAsync(proveedor.ProveedorId)
                : Result<ProveedorDetalle>.Fallo(Result.NoEncontrado(MensajeNoEncontrado));
        }
        catch (ValorDuplicadoException)
        {
            return DuplicateNit();
        }
    }

    private static Proveedor CreateEntity(ProveedorInput input)
    {
        var proveedor = new Proveedor { Estado = true };
        ApplyInputToProvider(proveedor, input);
        return proveedor;
    }

    private static void ApplyInputToProvider(Proveedor proveedor, ProveedorInput input)
    {
        proveedor.Nit = input.Nit;
        proveedor.RazonSocial = input.RazonSocial;
        proveedor.Telefono = input.Telefono;
        proveedor.Correo = input.Correo;
        proveedor.ContactoPrincipal = new ContactoProveedor
        {
            ProveedorId = proveedor.ProveedorId,
            Nombre = input.NombreContacto,
            Cargo = input.CargoContacto,
            Telefono = input.TelefonoContacto,
            Correo = input.CorreoContacto,
            EsPrincipal = true
        };
    }

    private static Result<ProveedorDetalle> DuplicateNit() =>
        Result<ProveedorDetalle>.Fallo(
            Result.Conflicto(ProveedorValidator.CampoNit, ProveedorValidator.MensajeNitDuplicado));
}
