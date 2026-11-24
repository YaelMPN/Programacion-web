using FacturPro.Api.Data;
using FacturPro.Api.DTOs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FacturPro.Api.Controllers;

[ApiController]
[Route("api/clientes")]
[Authorize(Roles = "Administrador,Facturista")]
public class ClientesController : ControllerBase
{
    private readonly AppDbContext _db;

    public ClientesController(AppDbContext db)
    {
        _db = db;
    }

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
}
