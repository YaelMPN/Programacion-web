using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;
using FacturPro.Api.Data;
using FacturPro.Api.DTOs;
using FacturPro.Api.Models;
using FacturPro.Api.Utils;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FacturPro.Api.Controllers;

[ApiController]
[Route("api/clientes")]
[Authorize(Roles = "Administrador,Facturista")]
public class ClientesController : BaseController
{
    public ClientesController(AppDbContext db) : base(db) { }

    [HttpGet]
    public async Task<IActionResult> Listar()
    {
        var clientes = await _db.Clientes
            .Where(c => c.Activo)
            .OrderBy(c => c.RazonSocial)
            .Select(c => new ClienteDto(c.IdCliente, c.Rfc, c.RazonSocial, c.RegimenFiscal, c.CodigoPostal, c.Email))
            .ToListAsync();

        return Ok(clientes);
    }

    [HttpPost]
    public async Task<IActionResult> Crear(ClienteRequest request)
    {
        var rfc = (request.Rfc ?? "").Trim().ToUpperInvariant();
        var razonSocial = (request.RazonSocial ?? "").Trim();
        var regimen = (request.RegimenFiscal ?? "").Trim();
        var cp = (request.CodigoPostal ?? "").Trim();
        var email = (request.Email ?? "").Trim().ToLowerInvariant();

        if (razonSocial.Length < 3 || razonSocial.Length > 180)
            return BadRequest(new { mensaje = "La razón social debe tener entre 3 y 180 caracteres." });

        if (!Regex.IsMatch(rfc, @"^[A-ZÑ&]{3,4}\d{6}[A-Z0-9]{3}$"))
            return BadRequest(new { mensaje = "El RFC no tiene un formato válido SAT (12 o 13 caracteres en mayúsculas)." });

        if (!Regex.IsMatch(regimen, @"^\d{3}$"))
            return BadRequest(new { mensaje = "El régimen fiscal debe ser una clave numérica SAT de 3 dígitos (ej. 601)." });

        if (!Regex.IsMatch(cp, @"^\d{5}$"))
            return BadRequest(new { mensaje = "El código postal debe contener exactamente 5 dígitos numéricos." });

        if (email.Length > 120 || !Regex.IsMatch(email, @"^[^\s@]+@[^\s@]+\.[^\s@]{2,}$") || !new EmailAddressAttribute().IsValid(email))
            return BadRequest(new { mensaje = "El correo electrónico no es válido." });

        if (await _db.Clientes.AnyAsync(c => c.Rfc == rfc))
            return Conflict(new { mensaje = $"Ya existe un cliente registrado con el RFC {rfc}." });

        var coincideConUsuarioInterno = await _db.Usuarios.AnyAsync(u => u.Email.ToLower() == email);
        var coincideConOtroCliente = await _db.Clientes.AnyAsync(c => c.Email.ToLower() == email);
        if (!ValidarDisponibilidadCorreo(email, coincideConUsuarioInterno, coincideConOtroCliente, out var errorCorreo))
            return BadRequest(new { mensaje = errorCorreo });

        var cliente = new Cliente
        {
            Rfc = rfc,
            RazonSocial = razonSocial,
            RegimenFiscal = regimen,
            CodigoPostal = cp,
            Email = email,
            Activo = true,
            CreadoEn = TiempoMx.Ahora()
        };
        _db.Clientes.Add(cliente);
        RegistrarBitacora("ALTA_CLIENTE", "clientes", rfc, $"Cliente {razonSocial} ({rfc}) registrado.");

        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            return Conflict(new { mensaje = "El RFC o correo electrónico ya se encuentra registrado en el padrón." });
        }

        return Ok(new ClienteDto(cliente.IdCliente, cliente.Rfc, cliente.RazonSocial, cliente.RegimenFiscal, cliente.CodigoPostal, cliente.Email));
    }

    public static bool ValidarDisponibilidadCorreo(
        string emailNormalizado,
        bool existeEnUsuariosInternos,
        bool existeEnClientes,
        out string mensajeError)
    {
        if (existeEnUsuariosInternos)
        {
            mensajeError = "No se puede registrar un correo perteneciente a un usuario interno del sistema.";
            return false;
        }

        if (existeEnClientes)
        {
            mensajeError = $"Ya existe otro cliente registrado con el correo electrónico {emailNormalizado}.";
            return false;
        }

        mensajeError = "";
        return true;
    }
}
