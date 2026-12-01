namespace Libreria.Servicio.Usuarios.Application.DTOs.Users;

public sealed record UserListItemDto(
    int Id,
    string FullName,
    string Username,
    string Email,
    string Role,
    string Status);
