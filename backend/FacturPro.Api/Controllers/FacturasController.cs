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

    [HttpGet]
    [Authorize(Roles = "Administrador,Facturista,Consulta")]
    public async Task<IActionResult> Listar()
    {
        var facturas = await _db.Facturas
            .Include(f => f.Cliente)
            .OrderByDescending(f => f.FechaEmision)
            .Select(f => new FacturaListaDto(f.IdFactura, f.FolioCompleto, f.UuidFiscal, f.Cliente.RazonSocial,
                f.Cliente.Rfc, f.FechaEmision, f.Total, f.SaldoPendiente, f.Estado))
            .ToListAsync();

        return Ok(facturas);
    }

    [HttpPost("{id}/pagos")]
    [Authorize(Roles = "Administrador,Facturista")]
    public async Task<IActionResult> RegistrarPago(int id, PagoRequest request)
    {
        var factura = await _db.Facturas.FirstOrDefaultAsync(f => f.IdFactura == id);
        if (factura == null)
            return NotFound(new { mensaje = "La factura no existe." });

        if (factura.Estado == "CANCELADA")
            return BadRequest(new { mensaje = "No se pueden registrar pagos en una factura cancelada." });

        if (request.Monto <= 0 || request.Monto > factura.SaldoPendiente)
            return BadRequest(new { mensaje = $"El monto debe ser mayor a 0 y no mayor al saldo pendiente ({factura.SaldoPendiente:C2})." });

        var idUsuario = UsuarioActualId();
        var parcialidades = await _db.Pagos.CountAsync(p => p.IdFactura == id);

        using var transaccion = await _db.Database.BeginTransactionAsync();

        var pago = new Pago
        {
            IdFactura = id,
            IdUsuario = idUsuario,
            FechaPago = DateTime.Now,
            Monto = request.Monto,
            FormaPago = request.FormaPago,
            NumParcialidad = parcialidades + 1
        };
        pago.UuidComplemento = await _timbrado.TimbrarPagoAsync(pago);
        _db.Pagos.Add(pago);

        factura.SaldoPendiente -= request.Monto;
        if (factura.SaldoPendiente == 0)
            factura.Estado = "PAGADA";

        RegistrarBitacora("PAGO_REGISTRADO", "pagos", factura.FolioCompleto,
            $"Abono de {request.Monto:C2} aplicado a {factura.FolioCompleto}. Saldo restante: {factura.SaldoPendiente:C2}.");

        await _db.SaveChangesAsync();
        await transaccion.CommitAsync();

        return Ok(new { folio = factura.FolioCompleto, saldo = factura.SaldoPendiente, estado = factura.Estado });
    }

    [HttpPost("{id}/cancelar")]
    [Authorize(Roles = "Administrador,Facturista")]
    public async Task<IActionResult> Cancelar(int id)
    {
        var factura = await _db.Facturas.FirstOrDefaultAsync(f => f.IdFactura == id);
        if (factura == null)
            return NotFound(new { mensaje = "La factura no existe." });

        if (factura.Estado == "CANCELADA")
            return BadRequest(new { mensaje = "La factura ya está cancelada." });

        // El SAT pide cancelar primero los complementos de pago
        if (await _db.Pagos.AnyAsync(p => p.IdFactura == id))
            return BadRequest(new { mensaje = "No se puede cancelar: la factura tiene abonos registrados." });

        const string motivo = "02 - Comprobante emitido con errores sin relación";
        await _timbrado.CancelarAsync(factura, motivo);

        factura.Estado = "CANCELADA";
        factura.SaldoPendiente = 0;
        factura.MotivoCancelacion = motivo;

        RegistrarBitacora("CANCELACION_CFDI", "facturas", factura.FolioCompleto,
            $"Se canceló el comprobante {factura.FolioCompleto}. Motivo: {motivo}.");

        await _db.SaveChangesAsync();

        return Ok(new { folio = factura.FolioCompleto, estado = factura.Estado });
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

        var idUsuario = UsuarioActualId();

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

        RegistrarBitacora("EMISION_CFDI", "facturas", factura.FolioCompleto,
            $"Factura {factura.FolioCompleto} timbrada por {total:C2}.");

        await _db.SaveChangesAsync();
        await transaccion.CommitAsync();

        return Ok(new EmitirFacturaResponse(factura.IdFactura, factura.FolioCompleto, factura.UuidFiscal, total, factura.Estado));
    }

    private int UsuarioActualId() => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    private void RegistrarBitacora(string accion, string entidad, string idRegistro, string detalle)
    {
        _db.Bitacora.Add(new BitacoraAuditoria
        {
            IdUsuario = UsuarioActualId(),
            ActorResumen = $"{User.FindFirstValue(ClaimTypes.Name)} ({User.FindFirstValue(ClaimTypes.Role)})",
            Accion = accion,
            Entidad = entidad,
            IdRegistro = idRegistro,
            Detalle = detalle,
            IpOrigen = HttpContext.Connection.RemoteIpAddress?.ToString()
        });
    }
}
