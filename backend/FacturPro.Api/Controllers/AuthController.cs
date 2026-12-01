using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using FacturPro.Api.Data;
using FacturPro.Api.DTOs;
using FacturPro.Api.Models;
using FacturPro.Api.Services;
using FacturPro.Api.Utils;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

namespace FacturPro.Api.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly IConfiguration _config;
    private readonly PasswordService _passwords;

    public AuthController(AppDbContext db, IConfiguration config, PasswordService passwords)
    {
        _db = db;
        _config = config;
        _passwords = passwords;
    }

    [HttpPost("login")]
    public async Task<IActionResult> Login(LoginRequest request)
    {
        var email = (request.Email ?? "").Trim().ToLowerInvariant();
        var password = request.Password ?? "";

        if (string.IsNullOrEmpty(email) || string.IsNullOrEmpty(password))
            return BadRequest(new { mensaje = "Ingresa tu correo electrónico y contraseña." });

        var usuario = await _db.Usuarios
            .Include(u => u.Rol)
            .FirstOrDefaultAsync(u => u.Email == email);

        if (usuario == null || !_passwords.VerificarYMigrar(password, usuario.PasswordHash, out var nuevoHashMigrado))
            return Unauthorized(new { mensaje = "Credenciales incorrectas. Verifica tu correo y contraseña." });

        if (!usuario.Activo)
            return StatusCode(403, new { mensaje = "Esta cuenta se encuentra desactivada. Contacta al Administrador." });

        if (nuevoHashMigrado != null)
            usuario.PasswordHash = nuevoHashMigrado;

        _db.Bitacora.Add(new BitacoraAuditoria
        {
            IdUsuario = usuario.IdUsuario,
            ActorResumen = $"{usuario.NombreCompleto} ({usuario.Rol.Nombre})",
            Accion = "INICIO_SESION",
            Entidad = "usuarios",
            IdRegistro = usuario.IdUsuario.ToString(),
            Detalle = $"Acceso autorizado al sistema con rol {usuario.Rol.Nombre}.",
            IpOrigen = HttpContext.Connection.RemoteIpAddress?.ToString(),
            FechaEvento = TiempoMx.Ahora()
        });
        await _db.SaveChangesAsync();

        var sesion = new UsuarioSesion(usuario.IdUsuario, usuario.NombreCompleto, usuario.Email, usuario.Rol.Nombre);
        return Ok(new LoginResponse(CrearToken(sesion), sesion));
    }

    private string CrearToken(UsuarioSesion usuario)
    {
        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, usuario.Id.ToString()),
            new Claim(ClaimTypes.Name, usuario.Nombre),
            new Claim(ClaimTypes.Email, usuario.Email),
            new Claim(ClaimTypes.Role, usuario.Rol)
        };

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_config["Jwt:Key"]!));
        var token = new JwtSecurityToken(
            issuer: _config["Jwt:Issuer"],
            audience: _config["Jwt:Audience"],
            claims: claims,
            expires: DateTime.UtcNow.AddHours(8),
            signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256));

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
