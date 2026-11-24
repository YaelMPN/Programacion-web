using FacturPro.Api.Data;
using FacturPro.Api.DTOs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FacturPro.Api.Controllers;

[ApiController]
[Route("api/productos")]
[Authorize(Roles = "Administrador,Facturista")]
public class ProductosController : ControllerBase
{
    private readonly AppDbContext _db;

    public ProductosController(AppDbContext db)
    {
        _db = db;
    }

    [HttpGet]
    public async Task<IActionResult> Listar()
    {
        var productos = await _db.Productos
            .Where(p => p.Activo)
            .OrderBy(p => p.Descripcion)
            .Select(p => new ProductoDto(p.IdProducto, p.ClaveSat, p.ClaveUnidad, p.Descripcion, p.PrecioUnitario, p.TasaIva))
            .ToListAsync();

        return Ok(productos);
    }
}
