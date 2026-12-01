using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;
using FacturPro.Api.Data;
using FacturPro.Api.DTOs;
using FacturPro.Api.Models;
using FacturPro.Api.Services;
using FacturPro.Api.Utils;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FacturPro.Api.Controllers;

[ApiController]
[Route("api/usuarios")]
[Authorize(Roles = "Administrador")]
public class UsuariosController : BaseController
{
    private readonly PasswordService _passwords;

    public UsuariosController(AppDbContext db, PasswordService passwords) : base(db)
    {
        _passwords = passwords;
    }

    [HttpGet]
    public async Task<IActionResult> Listar()
    {
        var usuarios = await _db.Usuarios
            .Include(u => u.Rol)
            .OrderBy(u => u.NombreCompleto)
            .Select(u => new UsuarioDto(u.IdUsuario, u.NombreCompleto, u.Email, u.Rol.Nombre, u.Activo))
            .ToListAsync();

        return Ok(usuarios);
    }

    [HttpPost]
    public async Task<IActionResult> Crear(UsuarioRequest request)
    {
        var nombre = (request.Nombre ?? "").Trim();
        var email = (request.Email ?? "").Trim().ToLowerInvariant();
        var password = request.Password ?? "";

        if (nombre.Length < 3 || nombre.Length > 120)
            return BadRequest(new { mensaje = "El nombre completo debe tener entre 3 y 120 caracteres." });

        if (email.Length > 120 || !Regex.IsMatch(email, @"^[^\s@]+@[^\s@]+\.[^\s@]{2,}$") || !new EmailAddressAttribute().IsValid(email))
            return BadRequest(new { mensaje = "El correo electrónico no tiene un formato válido." });

        if (!_passwords.ValidarFortaleza(password, out var errorPassword))
            return BadRequest(new { mensaje = errorPassword });

        var rol = await _db.Roles.FirstOrDefaultAsync(r => r.Nombre == request.Rol);
        if (rol == null)
            return BadRequest(new { mensaje = "El rol seleccionado no existe." });

        if (await _db.Usuarios.AnyAsync(u => u.Email == email))
            return Conflict(new { mensaje = "Ya existe un usuario registrado con ese correo." });

        var usuario = new Usuario
        {
            IdRol = rol.IdRol,
            NombreCompleto = nombre,
            Email = email,
            PasswordHash = _passwords.Hashear(password),
            Activo = true,
            CreadoEn = TiempoMx.Ahora()
        };
        _db.Usuarios.Add(usuario);
        RegistrarBitacora("ALTA_USUARIO", "usuarios", email, $"Se creó el usuario {email} con rol {rol.Nombre}.");

        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            return Conflict(new { mensaje = "Ya existe un usuario registrado con ese correo electrónico." });
        }

        return Ok(new UsuarioDto(usuario.IdUsuario, usuario.NombreCompleto, usuario.Email, rol.Nombre, usuario.Activo));
    }

    [HttpPost("{id}/estado")]
    public async Task<IActionResult> CambiarEstado(int id)
    {
        if (id == UsuarioActualId())
            return BadRequest(new { mensaje = "No puedes suspender tu propia cuenta." });

        var usuario = await _db.Usuarios.Include(u => u.Rol).FirstOrDefaultAsync(u => u.IdUsuario == id);
        if (usuario == null)
            return NotFound(new { mensaje = "El usuario no existe." });

        usuario.Activo = !usuario.Activo;
        var estado = usuario.Activo ? "Activo" : "Suspendido";
        RegistrarBitacora("ESTADO_USUARIO", "usuarios", usuario.Email, $"Usuario {usuario.Email} marcado como {estado}.");
        await _db.SaveChangesAsync();

        return Ok(new UsuarioDto(usuario.IdUsuario, usuario.NombreCompleto, usuario.Email, usuario.Rol.Nombre, usuario.Activo));
    }
}
