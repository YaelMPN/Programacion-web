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
        var unidad = (request.ClaveUnidad ?? "").Trim().ToUpperInvariant();
        var descripcion = (request.Descripcion ?? "").Trim();

        if (!Regex.IsMatch(claveSat, @"^\d{6,8}$"))
            return BadRequest(new { mensaje = "La clave SAT debe contener entre 6 y 8 dígitos numéricos (ej. 81111500)." });

        if (!Regex.IsMatch(unidad, @"^[A-Z0-9]{2,5}$"))
            return BadRequest(new { mensaje = "La clave de unidad SAT debe tener de 2 a 5 caracteres alfanuméricos (ej. E48, H87)." });

        if (descripcion.Length < 3 || descripcion.Length > 200)
            return BadRequest(new { mensaje = "La descripción del producto o servicio debe tener entre 3 y 200 caracteres." });

        if (request.PrecioUnitario < 0 || request.PrecioUnitario > 999999999m || request.TasaIva < 0 || request.TasaIva > 100)
            return BadRequest(new { mensaje = "El precio unitario debe ser válido y el IVA estar entre 0% y 100%." });

        var producto = new Producto
        {
            ClaveSat = claveSat,
            ClaveUnidad = unidad,
            Descripcion = descripcion,
            PrecioUnitario = Math.Round(request.PrecioUnitario, 2, MidpointRounding.AwayFromZero),
            TasaIva = Math.Round(request.TasaIva, 2, MidpointRounding.AwayFromZero),
            Activo = true,
            CreadoEn = TiempoMx.Ahora()
        };
        _db.Productos.Add(producto);
        RegistrarBitacora("ALTA_PRODUCTO", "productos_servicios", claveSat, $"Producto \"{descripcion}\" ({MonedaMx.Formatear(producto.PrecioUnitario)}) registrado.");

        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            return Conflict(new { mensaje = "No se pudo guardar el producto por conflicto de datos en el catálogo." });
        }

        return Ok(new ProductoDto(producto.IdProducto, producto.ClaveSat, producto.ClaveUnidad, producto.Descripcion, producto.PrecioUnitario, producto.TasaIva));
    }
}
