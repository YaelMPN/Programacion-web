using FacturPro.Api.Data;
using FacturPro.Api.DTOs;
using FacturPro.Api.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FacturPro.Api.Controllers;

[ApiController]
[Route("api/productos")]
[Authorize(Roles = "Administrador,Facturista")]
public class ProductosController : BaseController
{
    public ProductosController(AppDbContext db) : base(db) { }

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

    [HttpPost]
    public async Task<IActionResult> Crear(ProductoRequest request)
    {
        var claveSat = (request.ClaveSat ?? "").Trim();
        var unidad = (request.ClaveUnidad ?? "").Trim().ToUpper();
        var descripcion = (request.Descripcion ?? "").Trim();

        if (claveSat == "" || unidad == "" || descripcion == "")
            return BadRequest(new { mensaje = "La clave SAT, la unidad y la descripción son obligatorias." });

        if (request.PrecioUnitario < 0 || request.TasaIva < 0)
            return BadRequest(new { mensaje = "El precio y el IVA no pueden ser negativos." });

        var producto = new Producto
        {
            ClaveSat = claveSat,
            ClaveUnidad = unidad,
            Descripcion = descripcion,
            PrecioUnitario = request.PrecioUnitario,
            TasaIva = request.TasaIva,
            Activo = true
        };
        _db.Productos.Add(producto);
        RegistrarBitacora("ALTA_PRODUCTO", "productos_servicios", claveSat, $"Producto \"{descripcion}\" registrado.");
        await _db.SaveChangesAsync();

        return Ok(new ProductoDto(producto.IdProducto, producto.ClaveSat, producto.ClaveUnidad, producto.Descripcion, producto.PrecioUnitario, producto.TasaIva));
    }
}
