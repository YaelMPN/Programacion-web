using System.ComponentModel.DataAnnotations;
using FacturPro.Api.Data;
using FacturPro.Api.DTOs;
using FacturPro.Api.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FacturPro.Api.Controllers;

[ApiController]
[Route("api/usuarios")]
[Authorize(Roles = "Administrador")]
public class UsuariosController : BaseController
{
    public UsuariosController(AppDbContext db) : base(db) { }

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
        var email = (request.Email ?? "").Trim().ToLower();
        var password = request.Password ?? "";

        if (nombre == "")
            return BadRequest(new { mensaje = "El nombre es obligatorio." });

        if (!new EmailAddressAttribute().IsValid(email))
            return BadRequest(new { mensaje = "El correo electrónico no es válido." });

        if (password.Length < 8)
            return BadRequest(new { mensaje = "La contraseña debe tener al menos 8 caracteres." });

        var rol = await _db.Roles.FirstOrDefaultAsync(r => r.Nombre == request.Rol);
        if (rol == null)
            return BadRequest(new { mensaje = "El rol no existe." });

        if (await _db.Usuarios.AnyAsync(u => u.Email == email))
            return BadRequest(new { mensaje = "Ya existe un usuario con ese correo." });

        var usuario = new Usuario
        {
            IdRol = rol.IdRol,
            NombreCompleto = nombre,
            Email = email,
            PasswordHash = password, // Temporal: texto plano hasta que se pase a BCrypt (BCrypt.Net.BCrypt.HashPassword)
            Activo = true
        };
        _db.Usuarios.Add(usuario);
        RegistrarBitacora("ALTA_USUARIO", "usuarios", email, $"Se creó el usuario {email} con rol {rol.Nombre}.");
        await _db.SaveChangesAsync();

        return Ok(new UsuarioDto(usuario.IdUsuario, usuario.NombreCompleto, usuario.Email, rol.Nombre, usuario.Activo));
    }

    // Cambia el usuario de Activo a Suspendido y viceversa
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
