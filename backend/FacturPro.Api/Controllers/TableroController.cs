using FacturPro.Api.Data;
using FacturPro.Api.DTOs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FacturPro.Api.Controllers;

[ApiController]
[Route("api/tablero")]
[Authorize(Roles = "Administrador,Facturista,Consulta")]
public class TableroController : ControllerBase
{
    private readonly AppDbContext _db;

    public TableroController(AppDbContext db)
    {
        _db = db;
    }

    [HttpGet]
    public async Task<IActionResult> Obtener(string? estado)
    {
        // Acumulado global de todas las facturas vigentes (no canceladas)
        var vigentes = _db.Facturas.Where(f => f.Estado != "CANCELADA");

        var ventas = await vigentes.SumAsync(f => f.Total);
        var pendiente = await vigentes.SumAsync(f => f.SaldoPendiente);
        var timbrados = await vigentes.CountAsync();
        var indicadores = new Indicadores(ventas, ventas - pendiente, pendiente, timbrados);

        var consulta = _db.Facturas.Include(f => f.Cliente).AsQueryable();
        if (!string.IsNullOrEmpty(estado))
            consulta = consulta.Where(f => f.Estado == estado);

        var facturas = await consulta
            .OrderByDescending(f => f.FechaEmision)
            .Select(f => new FacturaReporte(f.FolioCompleto, f.UuidFiscal, f.Cliente.RazonSocial, f.Cliente.Rfc,
                f.FechaEmision, f.Total, f.SaldoPendiente, f.Estado))
            .ToListAsync();

        return Ok(new TableroResponse(indicadores, facturas));
    }
}
