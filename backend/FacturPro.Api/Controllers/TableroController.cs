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
        // Indicadores: facturas del mes actual que no estén canceladas
        var inicioMes = new DateTime(DateTime.Now.Year, DateTime.Now.Month, 1);
        var finMes = inicioMes.AddMonths(1);
        var delMes = _db.Facturas.Where(f => f.Estado != "CANCELADA" && f.FechaEmision >= inicioMes && f.FechaEmision < finMes);

        var ventas = await delMes.SumAsync(f => f.Total);
        var pendiente = await delMes.SumAsync(f => f.SaldoPendiente);
        var timbrados = await delMes.CountAsync();
        var indicadores = new Indicadores(ventas, ventas - pendiente, pendiente, timbrados);

        // Tabla del reporte, con filtro opcional por estado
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
