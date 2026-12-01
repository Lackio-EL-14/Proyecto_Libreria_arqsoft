using Microsoft.AspNetCore.DataProtection;

namespace Libreria.Client.Seguridad;

public sealed class UrlProtector : IUrlProtector
{
    private readonly IDataProtector _protector;

    public UrlProtector(IDataProtectionProvider provider)
    {
        _protector = provider.CreateProtector("Libreria.Seguridad.URLs.v1");
    }

    public string Cifrar(string id)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        return _protector.Protect(id);
    }

    public string? Descifrar(string textoCifrado)
    {
        if (string.IsNullOrWhiteSpace(textoCifrado))
        {
            return null;
        }

        try
        {
            var descifrado = _protector.Unprotect(textoCifrado);
            return string.IsNullOrWhiteSpace(descifrado) ? null : descifrado;
        }
        catch (System.Security.Cryptography.CryptographicException)
        {
            return null;
        }
    }
}
