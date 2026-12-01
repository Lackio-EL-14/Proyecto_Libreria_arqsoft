namespace Libreria.Client.DTOs.Usuarios;

public sealed record UserListItemDto(
    int Id,
    string FullName,
    string Username,
    string Email,
    string Role,
    string Status);
