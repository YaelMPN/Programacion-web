namespace FacturPro.Api.DTOs;

public record LoginRequest(string Email, string Password);

public record UsuarioSesion(int Id, string Nombre, string Email, string Rol);

public record LoginResponse(string Token, UsuarioSesion Usuario);
