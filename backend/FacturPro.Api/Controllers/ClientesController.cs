using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;
using FacturPro.Api.Data;
using FacturPro.Api.DTOs;
using FacturPro.Api.Models;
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
        var rfc = (request.Rfc ?? "").Trim().ToUpper();
        var razonSocial = (request.RazonSocial ?? "").Trim();
        var regimen = (request.RegimenFiscal ?? "").Trim();
        var cp = (request.CodigoPostal ?? "").Trim();
        var email = (request.Email ?? "").Trim().ToLower();

        if (razonSocial == "" || regimen == "")
            return BadRequest(new { mensaje = "La razón social y el régimen fiscal son obligatorios." });

        // RFC: 3 letras (moral) o 4 (física) + fecha AAMMDD + 3 de homoclave
        if (!Regex.IsMatch(rfc, @"^[A-ZÑ&]{3,4}\d{6}[A-Z0-9]{3}$"))
            return BadRequest(new { mensaje = "El RFC no tiene un formato válido (12 o 13 caracteres)." });

        if (!Regex.IsMatch(cp, @"^\d{5}$"))
            return BadRequest(new { mensaje = "El código postal debe tener 5 dígitos." });

        if (!new EmailAddressAttribute().IsValid(email))
            return BadRequest(new { mensaje = "El correo electrónico no es válido." });

        if (await _db.Clientes.AnyAsync(c => c.Rfc == rfc))
            return BadRequest(new { mensaje = $"Ya existe un cliente con el RFC {rfc}." });

        var cliente = new Cliente
        {
            Rfc = rfc,
            RazonSocial = razonSocial,
            RegimenFiscal = regimen,
            CodigoPostal = cp,
            Email = email,
            Activo = true
        };
        _db.Clientes.Add(cliente);
        RegistrarBitacora("ALTA_CLIENTE", "clientes", rfc, $"Cliente {razonSocial} ({rfc}) registrado.");
        await _db.SaveChangesAsync();

        return Ok(new ClienteDto(cliente.IdCliente, cliente.Rfc, cliente.RazonSocial, cliente.RegimenFiscal, cliente.CodigoPostal, cliente.Email));
    }
}
