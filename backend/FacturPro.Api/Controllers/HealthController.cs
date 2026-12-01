using FacturPro.Api.Data;
using FacturPro.Api.Utils;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FacturPro.Api.Controllers;

[ApiController]
[Route("api/health")]
public class HealthController : ControllerBase
{
    private readonly AppDbContext _db;

    public HealthController(AppDbContext db)
    {
        _db = db;
    }

    [HttpGet]
    [AllowAnonymous]
    public async Task<IActionResult> Verificar()
    {
        bool conectada;
        try
        {
            conectada = await _db.Database.CanConnectAsync();
        }
        catch
        {
            conectada = false;
        }

        var horaCdmx = TiempoMx.Ahora().ToString("yyyy-MM-ddTHH:mm:ss");

        if (!conectada)
        {
            return StatusCode(503, new
            {
                estado = "Degradado",
                baseDatos = "Sin conexión",
                horaCdmx,
                zonaHoraria = "America/Mexico_City"
            });
        }

        return Ok(new
        {
            estado = "OK",
            baseDatos = "Conectada",
            horaCdmx,
            zonaHoraria = "America/Mexico_City"
        });
    }
}
