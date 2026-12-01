namespace Libreria.Client.Seguridad;

/// <summary>
/// Cifra el Id de un registro antes de ponerlo en la página (formularios, enlaces) y lo descifra al
/// volver. Sirve para cualquier Id puro: <c>int</c> de los relacionales u <c>ObjectId</c> de Productos.
/// </summary>
public interface IUrlProtector
{
    string Cifrar(string id);

    /// <summary>El Id original, o <c>null</c> si el texto fue alterado o no lo cifró este Front.</summary>
    string? Descifrar(string textoCifrado);
}
