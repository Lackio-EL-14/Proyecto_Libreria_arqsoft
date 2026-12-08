using System.Net.Mail;
using Libreria.Servicio.Clientes.Application.Factories;
using Libreria.Servicio.Clientes.Application.Models;
using Libreria.Servicio.Clientes.Application.Ports.Secondary;
using Libreria.Servicio.Clientes.Domain;

namespace Libreria.Servicio.Clientes.Application.Validators;

public class ClienteValidator
{
    public const string CampoCiNit = nameof(ClienteInput.CiNit);
    public const string CampoRazonSocial = nameof(ClienteInput.RazonSocial);
    public const string CampoCorreo = nameof(ClienteInput.Correo);

    public const string MensajeCiNitDuplicado = "Ya existe un cliente registrado con ese CI/NIT.";

    private const int MaxCiNitLength = 30;
    private const int MaxRazonSocialLength = 200;
    private const int MaxCorreoLength = 254;

    private readonly IClienteRepository _repositorio;

    public ClienteValidator(ClienteRepositoryFactory fabrica)
    {
        _repositorio = fabrica.CrearRepositorio();
    }

    public void Normalizar(ClienteInput input)
    {
        input.CiNit = Texto.Normalizar(input.CiNit);
        input.RazonSocial = Texto.Normalizar(input.RazonSocial);
        input.Correo = Texto.NormalizarOpcional(input.Correo);
    }

    public async Task<Result> ValidarAsync(ClienteInput input, int? excluirId = null)
    {
        var formatResult = ValidateFormat(input);
        if (!formatResult.EsExito)
        {
            return formatResult;
        }

        return await CheckUniqueCiNitAsync(input.CiNit, excluirId);
    }

    private static Result ValidateFormat(ClienteInput input)
    {
        var errors = new Dictionary<string, string>();
        ValidateCiNit(input.CiNit, errors);
        ValidateRazonSocial(input.RazonSocial, errors);
        ValidateCorreo(input.Correo, errors);

        return errors.Count == 0
            ? Result.Exito()
            : Result.Validacion(errors);
    }

    private static void ValidateCiNit(string ciNit, Dictionary<string, string> errors)
    {
        if (string.IsNullOrWhiteSpace(ciNit))
        {
            errors[CampoCiNit] = "El CI/NIT es obligatorio.";
        }
        else if (ciNit.Length > MaxCiNitLength)
        {
            errors[CampoCiNit] = "El CI/NIT no puede superar los 30 caracteres.";
        }
    }

    private static void ValidateRazonSocial(string razonSocial, Dictionary<string, string> errors)
    {
        if (string.IsNullOrWhiteSpace(razonSocial))
        {
            errors[CampoRazonSocial] = "La razón social es obligatoria.";
        }
        else if (razonSocial.Length > MaxRazonSocialLength)
        {
            errors[CampoRazonSocial] = "La razón social no puede superar los 200 caracteres.";
        }
    }

    private static void ValidateCorreo(string? correo, Dictionary<string, string> errors)
    {
        if (correo is null)
        {
            return;
        }

        ValidateNonEmptyCorreo(correo, errors);
    }

    private static void ValidateNonEmptyCorreo(string correo, Dictionary<string, string> errors)
    {
        if (correo.Length > MaxCorreoLength)
        {
            errors[CampoCorreo] = "El correo no puede superar los 254 caracteres.";
        }
        else if (!IsValidEmail(correo))
        {
            errors[CampoCorreo] = "Ingrese un correo electrónico válido.";
        }
    }

    private static bool IsValidEmail(string correo) =>
        MailAddress.TryCreate(correo, out var address) && address.Address == correo;

    private async Task<Result> CheckUniqueCiNitAsync(string ciNit, int? excluirId)
    {
        var exists = await _repositorio.ExisteValorAsync(
            IClienteRepository.ColumnaCiNit, ciNit, excluirId);

        return exists
            ? Result.Conflicto(CampoCiNit, MensajeCiNitDuplicado)
            : Result.Exito();
    }
}
