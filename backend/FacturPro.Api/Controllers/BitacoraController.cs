using FacturPro.Api.Data;
using FacturPro.Api.DTOs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FacturPro.Api.Controllers;

[ApiController]
[Route("api/bitacora")]
[Authorize(Roles = "Administrador")]
public class BitacoraController : ControllerBase
{
    private readonly AppDbContext _db;

    public BitacoraController(AppDbContext db)
    {
        _db = db;
    }

    // Últimos 200 eventos, del más reciente al más antiguo
    [HttpGet]
    public async Task<IActionResult> Listar()
    {
        var eventos = await _db.Bitacora
            .OrderByDescending(b => b.IdEvento)
            .Take(200)
            .Select(b => new BitacoraDto(b.FechaEvento, b.ActorResumen, b.Accion, b.Detalle))
            .ToListAsync();

        return Ok(eventos);
    }
}
