using System.Security.Claims;
using FacturPro.Api.Data;
using FacturPro.Api.DTOs;
using FacturPro.Api.Models;
using FacturPro.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FacturPro.Api.Controllers;

[ApiController]
[Route("api/facturas")]
public class FacturasController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly TimbradoService _timbrado;

    public FacturasController(AppDbContext db, TimbradoService timbrado)
    {
        _db = db;
        _timbrado = timbrado;
    }

    [HttpPost]
    [Authorize(Roles = "Administrador,Facturista")]
    public async Task<IActionResult> Emitir(EmitirFacturaRequest request)
    {
        // Validaciones
        if (request.Conceptos == null || request.Conceptos.Count == 0)
            return BadRequest(new { mensaje = "La factura debe tener al menos un concepto." });

        if (request.Conceptos.Any(c => c.Cantidad <= 0 || c.PrecioUnitario < 0 || c.Descuento < 0 || c.TasaIva < 0 || c.TasaRetencion < 0))
            return BadRequest(new { mensaje = "Revisa los conceptos: cantidad mayor a 0 y sin valores negativos." });

        if (request.MetodoPago != "PUE" && request.MetodoPago != "PPD")
            return BadRequest(new { mensaje = "El método de pago debe ser PUE o PPD." });

        var cliente = await _db.Clientes.FirstOrDefaultAsync(c => c.IdCliente == request.IdCliente && c.Activo);
        if (cliente == null)
            return BadRequest(new { mensaje = "El cliente no existe o está inactivo." });

        var serie = await _db.Series.FirstOrDefaultAsync(s => s.IdSerie == request.IdSerie && s.Activa && s.TipoComprobante == "I");
        if (serie == null)
            return BadRequest(new { mensaje = "La serie no existe o está inactiva." });

        // Cálculo de importes (el backend no confía en los totales del navegador)
        var detalles = request.Conceptos.Select(c =>
        {
            var importe = Math.Round(c.Cantidad * c.PrecioUnitario, 2);
            var descuento = Math.Min(c.Descuento, importe);
            var baseImpuestos = importe - descuento;
            return new DetalleFactura
            {
                IdProducto = c.IdProducto,
                Descripcion = c.Descripcion,
                Cantidad = c.Cantidad,
                PrecioUnitario = c.PrecioUnitario,
                Descuento = descuento,
                TasaIva = c.TasaIva,
                MontoIva = Math.Round(baseImpuestos * c.TasaIva / 100, 2),
                TasaRetencion = c.TasaRetencion,
                MontoRetencion = Math.Round(baseImpuestos * c.TasaRetencion / 100, 2),
                Importe = importe
            };
        }).ToList();

        var subtotal = detalles.Sum(d => d.Importe);
        var totalDescuento = detalles.Sum(d => d.Descuento);
        var totalIva = detalles.Sum(d => d.MontoIva);
        var totalRetenciones = detalles.Sum(d => d.MontoRetencion);
        var total = subtotal - totalDescuento + totalIva - totalRetenciones;
        var esPue = request.MetodoPago == "PUE";

        var idUsuario = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var actor = $"{User.FindFirstValue(ClaimTypes.Name)} ({User.FindFirstValue(ClaimTypes.Role)})";

        // Transacción: folio + factura + detalle + bitácora, o nada
        using var transaccion = await _db.Database.BeginTransactionAsync();

        // Incremento directo en la BD para que dos facturas no tomen el mismo folio
        await _db.Series
            .Where(s => s.IdSerie == serie.IdSerie)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.FolioActual, x => x.FolioActual + 1));
        var folio = await _db.Series.Where(s => s.IdSerie == serie.IdSerie).Select(s => s.FolioActual).FirstAsync();

        var factura = new Factura
        {
            IdEmpresa = serie.IdEmpresa,
            IdCliente = cliente.IdCliente,
            IdUsuario = idUsuario,
            IdSerie = serie.IdSerie,
            Folio = folio,
            FolioCompleto = $"{serie.Nombre}-{folio}",
            FechaEmision = DateTime.Now,
            FormaPago = request.FormaPago,
            MetodoPago = request.MetodoPago,
            UsoCfdi = request.UsoCfdi,
            CorreoEnvio = request.CorreoEnvio,
            Subtotal = subtotal,
            Descuento = totalDescuento,
            TotalIva = totalIva,
            TotalRetenciones = totalRetenciones,
            Total = total,
            SaldoPendiente = esPue ? 0 : total,
            Estado = esPue ? "PAGADA" : "TIMBRADA",
            Detalles = detalles
        };
        factura.UuidFiscal = await _timbrado.TimbrarAsync(factura);
        _db.Facturas.Add(factura);

        _db.Bitacora.Add(new BitacoraAuditoria
        {
            IdUsuario = idUsuario,
            ActorResumen = actor,
            Accion = "EMISION_CFDI",
            Entidad = "facturas",
            IdRegistro = factura.FolioCompleto,
            Detalle = $"Factura {factura.FolioCompleto} timbrada por {total:C2}.",
            IpOrigen = HttpContext.Connection.RemoteIpAddress?.ToString()
        });

        await _db.SaveChangesAsync();
        await transaccion.CommitAsync();

        return Ok(new EmitirFacturaResponse(factura.IdFactura, factura.FolioCompleto, factura.UuidFiscal, total, factura.Estado));
    }
}
