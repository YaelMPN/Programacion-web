using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;
using FacturPro.Api.Data;
using FacturPro.Api.DTOs;
using FacturPro.Api.Models;
using FacturPro.Api.Services;
using FacturPro.Api.Utils;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FacturPro.Api.Controllers;

[ApiController]
[Route("api/facturas")]
public class FacturasController : BaseController
{
    private readonly TimbradoService _timbrado;
    private readonly CalculadoraFiscalService _calculadora;
    private readonly ComprobanteDocumentService _documentos;
    private readonly EmailService _email;

    public FacturasController(
        AppDbContext db,
        TimbradoService timbrado,
        CalculadoraFiscalService calculadora,
        ComprobanteDocumentService documentos,
        EmailService email) : base(db)
    {
        _timbrado = timbrado;
        _calculadora = calculadora;
        _documentos = documentos;
        _email = email;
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

    [HttpGet("{id}/xml")]
    [Authorize(Roles = "Administrador,Facturista,Consulta")]
    public async Task<IActionResult> DescargarXml(int id)
    {
        var factura = await CargarFacturaCompletaAsync(id);
        if (factura == null)
            return NotFound(new { mensaje = "La factura solicitada no existe." });

        var emisor = factura.Empresa ?? await ObtenerEmisorDefaultAsync();
        var xmlBytes = _documentos.GenerarXml(factura, emisor);
        return File(xmlBytes, "application/xml; charset=utf-8", $"{factura.FolioCompleto}.xml");
    }

    [HttpGet("{id}/pdf")]
    [Authorize(Roles = "Administrador,Facturista,Consulta")]
    public async Task<IActionResult> DescargarPdf(int id)
    {
        var factura = await CargarFacturaCompletaAsync(id);
        if (factura == null)
            return NotFound(new { mensaje = "La factura solicitada no existe." });

        var emisor = factura.Empresa ?? await ObtenerEmisorDefaultAsync();
        var pdfBytes = _documentos.GenerarPdf(factura, emisor);
        return File(pdfBytes, "application/pdf", $"{factura.FolioCompleto}.pdf");
    }

    [HttpPost("{id}/pagos")]
    [Authorize(Roles = "Administrador,Facturista")]
    public async Task<IActionResult> RegistrarPago(int id, PagoRequest request)
    {
        var factura = await _db.Facturas.FirstOrDefaultAsync(f => f.IdFactura == id);
        if (factura == null)
            return NotFound(new { mensaje = "La factura no existe." });

        var formaPago = (request.FormaPago ?? "").Trim();
        if (!Regex.IsMatch(formaPago, @"^\d{2}$"))
            return BadRequest(new { mensaje = "Selecciona una forma de pago SAT válida." });

        var validacion = _calculadora.ValidarYAplicarAbono(factura.Estado, factura.SaldoPendiente, request.Monto);
        if (!validacion.EsValido)
            return BadRequest(new { mensaje = validacion.Error });

        var idUsuario = UsuarioActualId();
        var parcialidades = await _db.Pagos.CountAsync(p => p.IdFactura == id);
        var montoAplicado = Math.Round(request.Monto, 2, MidpointRounding.AwayFromZero);

        try
        {
            using var transaccion = await _db.Database.BeginTransactionAsync();

            var pago = new Pago
            {
                IdFactura = id,
                IdUsuario = idUsuario,
                FechaPago = TiempoMx.Ahora(),
                Monto = montoAplicado,
                FormaPago = formaPago,
                NumParcialidad = parcialidades + 1
            };
            pago.UuidComplemento = await _timbrado.TimbrarPagoAsync(pago);
            _db.Pagos.Add(pago);

            factura.SaldoPendiente = validacion.NuevoSaldo;
            factura.Estado = validacion.NuevoEstado;

            RegistrarBitacora(
                "PAGO_REGISTRADO",
                "pagos",
                factura.FolioCompleto,
                $"Abono de {MonedaMx.Formatear(montoAplicado)} aplicado a {factura.FolioCompleto}. Saldo restante: {MonedaMx.Formatear(factura.SaldoPendiente)}.");

            await _db.SaveChangesAsync();
            await transaccion.CommitAsync();
        }
        catch (DbUpdateException)
        {
            return Conflict(new { mensaje = "Conflicto al registrar el abono. Actualiza el comprobante e intenta nuevamente." });
        }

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
            return BadRequest(new { mensaje = "La factura ya se encuentra cancelada." });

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
        var calculo = _calculadora.Calcular(request.Conceptos, request.MetodoPago);
        if (!calculo.EsValido)
            return BadRequest(new { mensaje = calculo.Error });

        var formaPago = (request.FormaPago ?? "03").Trim();
        var usoCfdi = (request.UsoCfdi ?? "G03").Trim().ToUpperInvariant();
        if (!Regex.IsMatch(formaPago, @"^\d{2}$"))
            return BadRequest(new { mensaje = "La forma de pago debe ser una clave SAT válida de 2 dígitos." });

        if (request.MetodoPago == "PPD" && formaPago != "99")
            return BadRequest(new { mensaje = "Para método de pago PPD (parcialidades o diferido), la forma de pago SAT debe ser 99 - Por definir." });

        if (request.MetodoPago == "PUE" && formaPago == "99")
            return BadRequest(new { mensaje = "Para método de pago PUE (una sola exhibición), la forma de pago no puede ser 99 - Por definir." });

        if (!Regex.IsMatch(usoCfdi, @"^[A-Z0-9]{3,4}$"))
            return BadRequest(new { mensaje = "El uso de CFDI no tiene un formato SAT válido." });

        var correoEnvio = (request.CorreoEnvio ?? "").Trim().ToLowerInvariant();
        if (!string.IsNullOrEmpty(correoEnvio) &&
            (correoEnvio.Length > 120 || !Regex.IsMatch(correoEnvio, @"^[^\s@]+@[^\s@]+\.[^\s@]{2,}$") || !new EmailAddressAttribute().IsValid(correoEnvio)))
        {
            return BadRequest(new { mensaje = "El correo electrónico de envío no tiene un formato válido." });
        }

        var idsProductos = request.Conceptos
            .Where(c => c.IdProducto.HasValue)
            .Select(c => c.IdProducto!.Value)
            .Distinct()
            .ToList();
        if (idsProductos.Count > 0)
        {
            var encontrados = await _db.Productos.CountAsync(p => p.Activo && idsProductos.Contains(p.IdProducto));
            if (encontrados != idsProductos.Count)
                return BadRequest(new { mensaje = "Uno o más productos seleccionados no existen o están inactivos en el catálogo." });
        }

        var cliente = await _db.Clientes.FirstOrDefaultAsync(c => c.IdCliente == request.IdCliente && c.Activo);
        if (cliente == null)
            return BadRequest(new { mensaje = "El cliente receptor no existe o está inactivo." });

        var serie = await _db.Series.FirstOrDefaultAsync(s => s.IdSerie == request.IdSerie && s.Activa && s.TipoComprobante == "I");
        if (serie == null)
            return BadRequest(new { mensaje = "La serie seleccionada no existe o está inactiva." });

        var idUsuario = UsuarioActualId();
        var ahoraMx = TiempoMx.Ahora();

        Factura factura;
        try
        {
            using var transaccion = await _db.Database.BeginTransactionAsync();

            await _db.Series
                .Where(s => s.IdSerie == serie.IdSerie)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.FolioActual, x => x.FolioActual + 1));
            var folio = await _db.Series.Where(s => s.IdSerie == serie.IdSerie).Select(s => s.FolioActual).FirstAsync();

            factura = new Factura
            {
                IdEmpresa = serie.IdEmpresa,
                IdCliente = cliente.IdCliente,
                IdUsuario = idUsuario,
                IdSerie = serie.IdSerie,
                Folio = folio,
                FolioCompleto = $"{serie.Nombre}-{folio}",
                FechaEmision = ahoraMx,
                CreadoEn = ahoraMx,
                FormaPago = formaPago,
                MetodoPago = request.MetodoPago,
                UsoCfdi = usoCfdi,
                CorreoEnvio = string.IsNullOrEmpty(correoEnvio) ? cliente.Email : correoEnvio,
                Subtotal = calculo.Subtotal,
                Descuento = calculo.TotalDescuento,
                TotalIva = calculo.TotalIva,
                TotalRetenciones = calculo.TotalRetenciones,
                Total = calculo.Total,
                SaldoPendiente = calculo.SaldoPendiente,
                Estado = calculo.EstadoInicial,
                Detalles = calculo.Detalles
            };
            factura.UuidFiscal = await _timbrado.TimbrarAsync(factura);
            _db.Facturas.Add(factura);

            RegistrarBitacora(
                "EMISION_CFDI",
                "facturas",
                factura.FolioCompleto,
                $"Factura {factura.FolioCompleto} timbrada por {MonedaMx.Formatear(calculo.Total)}.");

            await _db.SaveChangesAsync();
            await transaccion.CommitAsync();
        }
        catch (DbUpdateException)
        {
            return Conflict(new { mensaje = "Conflicto de concurrencia al asignar el folio fiscal. Intenta nuevamente." });
        }

        bool correoEnviado = false;
        string? mensajeCorreo = null;

        if (request.EnviarCorreo)
        {
            var facturaCompleta = await CargarFacturaCompletaAsync(factura.IdFactura) ?? factura;
            facturaCompleta.Cliente ??= cliente;
            facturaCompleta.Serie ??= serie;
            var emisor = facturaCompleta.Empresa ?? await ObtenerEmisorDefaultAsync();

            var xmlBytes = _documentos.GenerarXml(facturaCompleta, emisor);
            var pdfBytes = _documentos.GenerarPdf(facturaCompleta, emisor);
            var envio = await _email.EnviarComprobanteAsync(facturaCompleta, factura.CorreoEnvio, xmlBytes, pdfBytes);

            correoEnviado = envio.Enviado;
            mensajeCorreo = envio.Mensaje;

            if (envio.Enviado)
            {
                try
                {
                    RegistrarBitacora("ENVIO_CFDI", "facturas", factura.FolioCompleto,
                        $"XML y PDF de {factura.FolioCompleto} enviados a {factura.CorreoEnvio}.");
                    await _db.SaveChangesAsync();
                }
                catch
                {
                    // No interrumpir la respuesta exitosa si falla el registro secundario en bitácora
                }
            }
        }

        return Ok(new EmitirFacturaResponse(
            factura.IdFactura,
            factura.FolioCompleto,
            factura.UuidFiscal,
            calculo.Total,
            factura.Estado,
            correoEnviado,
            mensajeCorreo));
    }

    private Task<Factura?> CargarFacturaCompletaAsync(int id) =>
        _db.Facturas
            .Include(f => f.Cliente)
            .Include(f => f.Serie)
            .Include(f => f.Empresa)
            .Include(f => f.Detalles)
                .ThenInclude(d => d.Producto)
            .FirstOrDefaultAsync(f => f.IdFactura == id);

    private async Task<EmpresaEmisora> ObtenerEmisorDefaultAsync() =>
        await _db.Empresas.FirstOrDefaultAsync() ?? new EmpresaEmisora
        {
            Rfc = "FPR260101AB0",
            RazonSocial = "FacturPro Enterprise S.A. de C.V.",
            RegimenFiscal = "601",
            CodigoPostal = "08400",
            DomicilioFiscal = "Ciudad de México, México",
            EmailContacto = "facturacion@facturpro.mx"
        };
}
