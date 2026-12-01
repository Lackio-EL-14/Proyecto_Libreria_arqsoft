namespace Libreria.Client.DTOs.Common;

/// <summary>Archivo que devuelve un microservicio (por ejemplo, el PDF de un reporte), listo para entregarlo al navegador.</summary>
public sealed record ArchivoApi(byte[] Contenido, string NombreArchivo, string TipoContenido);
