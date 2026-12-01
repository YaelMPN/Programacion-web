namespace FacturPro.Api.DTOs;

public record UsuarioDto(int Id, string Nombre, string Email, string Rol, bool Activo);

public record UsuarioRequest(string Nombre, string Email, string Rol, string Password);

public record BitacoraDto(DateTime Fecha, string? Actor, string Accion, string? Detalle);
