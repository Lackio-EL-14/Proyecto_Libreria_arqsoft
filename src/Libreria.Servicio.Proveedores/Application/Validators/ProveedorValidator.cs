using System.Net.Mail;
using Libreria.Servicio.Proveedores.Application.Factories;
using Libreria.Servicio.Proveedores.Application.Models;
using Libreria.Servicio.Proveedores.Application.Ports.Secondary;
using Libreria.Servicio.Proveedores.Domain;

namespace Libreria.Servicio.Proveedores.Application.Validators;

public sealed class ProveedorValidator
{
    public const string CampoNit = nameof(ProveedorInput.Nit);
    public const string MensajeNitDuplicado = "Ya existe un proveedor registrado con ese NIT.";

    private readonly IProveedorRepository _repositorio;

    public ProveedorValidator(ProveedorRepositoryFactory fabrica)
    {
        _repositorio = fabrica.CrearRepositorio();
    }

    public void Normalizar(ProveedorInput input)
    {
        input.Nit = Texto.Normalizar(input.Nit);
        input.RazonSocial = Texto.Normalizar(input.RazonSocial);
        input.Telefono = Texto.NormalizarOpcional(input.Telefono);
        input.Correo = Texto.NormalizarOpcional(input.Correo);
        input.NombreContacto = Texto.Normalizar(input.NombreContacto);
        input.CargoContacto = Texto.NormalizarOpcional(input.CargoContacto);
        input.TelefonoContacto = Texto.NormalizarOpcional(input.TelefonoContacto);
        input.CorreoContacto = Texto.NormalizarOpcional(input.CorreoContacto);
    }

    public async Task<Result> ValidarAsync(ProveedorInput input, int? excluirId = null)
    {
        var formatResult = ValidateFormat(input);
        if (!formatResult.EsExito)
        {
            return formatResult;
        }

        return await CheckUniqueNitAsync(input.Nit, excluirId);
    }

    private static Result ValidateFormat(ProveedorInput input)
    {
        var errors = new Dictionary<string, string>();
        ValidateProviderFields(input, errors);
        ValidateContactFields(input, errors);
        ValidateContactChannel(input, errors);

        return errors.Count == 0
            ? Result.Exito()
            : Result.Validacion(errors);
    }

    private static void ValidateProviderFields(ProveedorInput input, IDictionary<string, string> errors)
    {
        ValidateRequiredMax(errors, nameof(input.Nit), input.Nit,
            "El NIT es obligatorio.", "El NIT no puede superar los 30 caracteres.", 30);
        ValidateRequiredMax(errors, nameof(input.RazonSocial), input.RazonSocial,
            "La razón social es obligatoria.", "La razón social no puede superar los 200 caracteres.", 200);
        ValidateOptionalMax(errors, nameof(input.Telefono), input.Telefono,
            "El teléfono no puede superar los 30 caracteres.", 30);
        ValidateEmail(errors, nameof(input.Correo), input.Correo, "El correo del proveedor");
    }

    private static void ValidateContactFields(ProveedorInput input, IDictionary<string, string> errors)
    {
        ValidateRequiredMax(errors, nameof(input.NombreContacto), input.NombreContacto,
            "El nombre del contacto es obligatorio.", "El nombre del contacto no puede superar los 150 caracteres.", 150);
        ValidateOptionalMax(errors, nameof(input.CargoContacto), input.CargoContacto,
            "El cargo del contacto no puede superar los 100 caracteres.", 100);
        ValidateOptionalMax(errors, nameof(input.TelefonoContacto), input.TelefonoContacto,
            "El teléfono del contacto no puede superar los 30 caracteres.", 30);
        ValidateEmail(errors, nameof(input.CorreoContacto), input.CorreoContacto, "El correo del contacto");
    }

    private static void ValidateContactChannel(ProveedorInput input, IDictionary<string, string> errors)
    {
        if (string.IsNullOrWhiteSpace(input.TelefonoContacto) && string.IsNullOrWhiteSpace(input.CorreoContacto))
        {
            errors[nameof(input.TelefonoContacto)] =
                "Ingrese al menos un teléfono o correo para el contacto principal.";
        }
    }

    private static void ValidateRequiredMax(
        IDictionary<string, string> errors,
        string field,
        string? value,
        string requiredMessage,
        string maxMessage,
        int max)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            errors[field] = requiredMessage;
        }
        else if (value.Length > max)
        {
            errors[field] = maxMessage;
        }
    }

    private static void ValidateOptionalMax(
        IDictionary<string, string> errors,
        string field,
        string? value,
        string maxMessage,
        int max)
    {
        if (value?.Length > max)
        {
            errors[field] = maxMessage;
        }
    }

    private static void ValidateEmail(
        IDictionary<string, string> errors,
        string field,
        string? value,
        string label)
    {
        if (value is null)
        {
            return;
        }

        ValidateNonEmptyEmail(errors, field, value, label);
    }

    private static void ValidateNonEmptyEmail(
        IDictionary<string, string> errors,
        string field,
        string value,
        string label)
    {
        if (value.Length > 254)
        {
            errors[field] = $"{label} no puede superar los 254 caracteres.";
        }
        else if (!IsValidEmail(value))
        {
            errors[field] = $"{label} no es válido.";
        }
    }

    private static bool IsValidEmail(string value) =>
        MailAddress.TryCreate(value, out var address) && address.Address == value;

    private async Task<Result> CheckUniqueNitAsync(string nit, int? excluirId)
    {
        var exists = await _repositorio.ExisteValorAsync(IProveedorRepository.ColumnaNit, nit, excluirId);
        return exists
            ? Result.Conflicto(CampoNit, MensajeNitDuplicado)
            : Result.Exito();
    }
}
