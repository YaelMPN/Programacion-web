using FacturPro.Api.Data;
using FacturPro.Api.DTOs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FacturPro.Api.Controllers;

[ApiController]
[Route("api/series")]
[Authorize(Roles = "Administrador,Facturista")]
public class SeriesController : ControllerBase
{
    private readonly AppDbContext _db;

    public SeriesController(AppDbContext db)
    {
        _db = db;
    }

    // Solo series de ingreso (facturas) activas
    [HttpGet]
    public async Task<IActionResult> Listar()
    {
        var series = await _db.Series
            .Where(s => s.Activa && s.TipoComprobante == "I")
            .OrderBy(s => s.Nombre)
            .Select(s => new SerieDto(s.IdSerie, s.Nombre, s.Descripcion, s.FolioActual + 1))
            .ToListAsync();

        return Ok(series);
    }
}
