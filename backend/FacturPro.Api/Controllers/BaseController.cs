using System.Security.Claims;
using FacturPro.Api.Data;
using FacturPro.Api.Models;
using FacturPro.Api.Utils;
using Microsoft.AspNetCore.Mvc;

namespace FacturPro.Api.Controllers;

// Métodos comunes para los controladores que registran acciones en la bitácora
public abstract class BaseController : ControllerBase
{
    protected readonly AppDbContext _db;

    protected BaseController(AppDbContext db)
    {
        _db = db;
    }

    protected int UsuarioActualId() => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    protected void RegistrarBitacora(string accion, string entidad, string idRegistro, string detalle)
    {
        _db.Bitacora.Add(new BitacoraAuditoria
        {
            IdUsuario = UsuarioActualId(),
            ActorResumen = $"{User.FindFirstValue(ClaimTypes.Name)} ({User.FindFirstValue(ClaimTypes.Role)})",
            Accion = accion,
            Entidad = entidad,
            IdRegistro = idRegistro,
            Detalle = detalle,
            IpOrigen = HttpContext?.Connection?.RemoteIpAddress?.ToString(),
            FechaEvento = TiempoMx.Ahora()
        });
    }
}
