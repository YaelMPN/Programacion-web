using System.Text;
using System.Xml.Linq;
using FacturPro.Api.Controllers;
using FacturPro.Api.DTOs;
using FacturPro.Api.Models;
using FacturPro.Api.Services;
using FacturPro.Api.Utils;
using Xunit;

namespace FacturPro.Tests;

public class FacturProUnitTests
{
    [Fact]
    public void CalculadoraFiscal_CalculaSubtotalDescuentoIvaRetencionesYTotal_EnPpd()
    {
        var calc = new CalculadoraFiscalService();
        var conceptos = new List<ConceptoRequest>
        {
            // Bruto: 50,000 | Desc: 1,000 | Base: 49,000 | IVA 16%: 7,840 | Ret 1.25%: 612.50
            new(1, "Licenciamiento empresarial anual", 2m, 25000m, 1000m, 16m, 1.25m),
            // Bruto: 10,000 | Desc: 0 | Base: 10,000 | IVA 16%: 1,600 | Ret 0%: 0
            new(2, "Soporte técnico especializado", 1m, 10000m, 0m, 16m, 0m)
        };

        var res = calc.Calcular(conceptos, "PPD");

        Assert.True(res.EsValido);
        Assert.Equal(60000.00m, res.Subtotal);
        Assert.Equal(1000.00m, res.TotalDescuento);
        Assert.Equal(9440.00m, res.TotalIva);
        Assert.Equal(612.50m, res.TotalRetenciones);
        Assert.Equal(67827.50m, res.Total);
        Assert.Equal(67827.50m, res.SaldoPendiente);
        Assert.Equal("TIMBRADA", res.EstadoInicial);
    }

    [Fact]
    public void CalculadoraFiscal_TopaDescuentoYMarcaPagada_EnMetodoPue()
    {
        var calc = new CalculadoraFiscalService();
        var conceptos = new List<ConceptoRequest>
        {
            new(1, "Consultoría fiscal", 1m, 5000m, 8000m, 16m, 0m)
        };

        var res = calc.Calcular(conceptos, "PUE");

        Assert.True(res.EsValido);
        Assert.Equal(5000.00m, res.Subtotal);
        Assert.Equal(5000.00m, res.TotalDescuento);
        Assert.Equal(0.00m, res.TotalIva);
        Assert.Equal(0.00m, res.Total);
        Assert.Equal(0.00m, res.SaldoPendiente);
        Assert.Equal("PAGADA", res.EstadoInicial);
    }

    [Fact]
    public void CalculadoraFiscal_RechazaCantidadesCeroOValoresNegativos()
    {
        var calc = new CalculadoraFiscalService();

        var cantidadCero = calc.Calcular([new(1, "Servicio", 0m, 100m, 0m, 16m, 0m)], "PUE");
        var precioNegativo = calc.Calcular([new(1, "Servicio", 1m, -50m, 0m, 16m, 0m)], "PUE");

        Assert.False(cantidadCero.EsValido);
        Assert.False(precioNegativo.EsValido);
    }

    [Fact]
    public void ValidacionAbonos_ControlaSaldoCancelacionYLiquidacionTotal()
    {
        var calc = new CalculadoraFiscalService();

        var enCancelada = calc.ValidarYAplicarAbono("CANCELADA", 1000m, 500m);
        Assert.False(enCancelada.EsValido);

        var excedente = calc.ValidarYAplicarAbono("TIMBRADA", 16800m, 20000m);
        Assert.False(excedente.EsValido);
        Assert.Contains("$16,800.00 MXN", excedente.Error);
        Assert.DoesNotContain("€", excedente.Error);

        var abonoParcial = calc.ValidarYAplicarAbono("TIMBRADA", 16800m, 6800m);
        Assert.True(abonoParcial.EsValido);
        Assert.Equal(10000m, abonoParcial.NuevoSaldo);
        Assert.Equal("TIMBRADA", abonoParcial.NuevoEstado);

        var liquidacion = calc.ValidarYAplicarAbono("TIMBRADA", 10000m, 10000m);
        Assert.True(liquidacion.EsValido);
        Assert.Equal(0m, liquidacion.NuevoSaldo);
        Assert.Equal("PAGADA", liquidacion.NuevoEstado);
    }

    [Fact]
    public async Task TimbradoService_GeneraUuidFiscalValidoYUnico()
    {
        var service = new TimbradoService();
        var factura = new Factura { FolioCompleto = "INV-2001" };
        var pago = new Pago { Monto = 1500m };

        var uuidFactura = await service.TimbrarAsync(factura);
        var uuidPago = await service.TimbrarPagoAsync(pago);

        Assert.Equal(36, uuidFactura.Length);
        Assert.True(Guid.TryParse(uuidFactura, out _));
        Assert.Equal(uuidFactura.ToUpperInvariant(), uuidFactura);
        Assert.NotEqual(uuidFactura, uuidPago);
    }

    [Fact]
    public void PasswordService_HasheaVerificaYMigraTextoPlanoABcrypt()
    {
        var passwords = new PasswordService();

        // 1. Migración transparente desde texto plano del seed
        bool loginSeed = passwords.VerificarYMigrar("Admin123*", "Admin123*", out var hashMigrado);
        Assert.True(loginSeed);
        Assert.NotNull(hashMigrado);
        Assert.True(passwords.EsHashBcrypt(hashMigrado));
        Assert.NotEqual("Admin123*", hashMigrado);

        // 2. Inicio de sesión posterior ya contra hash BCrypt (sin re-migrar)
        bool loginPosterior = passwords.VerificarYMigrar("Admin123*", hashMigrado, out var segundoMigrado);
        Assert.True(loginPosterior);
        Assert.Null(segundoMigrado);

        // 3. Rechazo de contraseña incorrecta y validación de fortaleza
        Assert.False(passwords.VerificarYMigrar("Incorrecta99*", hashMigrado, out _));
        Assert.False(passwords.ValidarFortaleza("debil123", out _));
        Assert.True(passwords.ValidarFortaleza("Segura2026*", out _));
    }

    [Fact]
    public void ComprobanteDocumentService_GeneraXmlCfdi40YPdfConAcentosYSaltoDeLinea()
    {
        var docService = new ComprobanteDocumentService();
        var emisor = new EmpresaEmisora
        {
            Rfc = "FPR260101AB0",
            RazonSocial = "FacturPro Tecnología y Soluciones de Facturación S.A. de C.V.",
            RegimenFiscal = "601",
            CodigoPostal = "08400",
            DomicilioFiscal = "Ciudad de México, México"
        };

        var factura = new Factura
        {
            Folio = 1042,
            FolioCompleto = "INV-1042",
            FechaEmision = new DateTime(2026, 11, 30, 14, 30, 0),
            FormaPago = "03",
            MetodoPago = "PUE",
            UsoCfdi = "G03",
            Subtotal = 14500m,
            Descuento = 0m,
            TotalIva = 2320m,
            TotalRetenciones = 0m,
            Total = 16820m,
            SaldoPendiente = 0m,
            Estado = "PAGADA",
            UuidFiscal = "3A1B9C7D-4E2F-48A1-9B0C-77889900AABB",
            Cliente = new Cliente
            {
                Rfc = "LOG020915XY9",
                RazonSocial = "Compañía de Logística y Distribución Estratégica Metropolitana del Pacífico S.A. de C.V.",
                RegimenFiscal = "601",
                CodigoPostal = "54000",
                Email = "facturas@logistica-metro.com"
            },
            Detalles =
            [
                new DetalleFactura
                {
                    Descripcion = "Servicio integral de distribución, coordinación logística nacional, monitoreo satelital y gestión aduanal especializada para mercancías refrigeradas en ruta metropolitana",
                    Cantidad = 1m,
                    PrecioUnitario = 14500m,
                    Descuento = 0m,
                    TasaIva = 16m,
                    MontoIva = 2320m,
                    TasaRetencion = 0m,
                    MontoRetencion = 0m,
                    Importe = 14500m,
                    Producto = new Producto { ClaveSat = "78101800", ClaveUnidad = "E48" }
                }
            ]
        };

        var xmlBytes = docService.GenerarXml(factura, emisor);
        var xmlTexto = Encoding.UTF8.GetString(xmlBytes);
        var xdoc = XDocument.Parse(xmlTexto);

        Assert.Equal("4.0", xdoc.Root?.Attribute("Version")?.Value);
        Assert.Contains("Compañía de Logística y Distribución", xmlTexto);
        Assert.Contains("3A1B9C7D-4E2F-48A1-9B0C-77889900AABB", xmlTexto);

        var pdfBytes = docService.GenerarPdf(factura, emisor);
        var pdfAscii = Encoding.ASCII.GetString(pdfBytes);

        Assert.StartsWith("%PDF-1.4", pdfAscii);
        Assert.Contains("/Encoding /WinAnsiEncoding", pdfAscii);
        Assert.Contains(@"\361", pdfAscii); // 'ñ' en octal WinAnsi (0xF1 = 0361)
        Assert.Contains(@"\363", pdfAscii); // 'ó' en octal WinAnsi (0xF3 = 0363)
        Assert.Contains("%%EOF", pdfAscii);
    }

    [Fact]
    public void TiempoYMonedaMx_FormateanHoraCdmxYPesosSinSimboloEuro()
    {
        var textoMoneda = MonedaMx.Formatear(56800.5m);
        var ahora = TiempoMx.Ahora();

        Assert.Equal("$56,800.50 MXN", textoMoneda);
        Assert.DoesNotContain("€", textoMoneda);
        Assert.Equal(DateTimeKind.Unspecified, ahora.Kind);
    }

    [Fact]
    public void ClientesController_RechazaCorreoInternoYCorreoDuplicado()
    {
        bool okInterno = ClientesController.ValidarDisponibilidadCorreo(
            "admin@facturpro.mx",
            existeEnUsuariosInternos: true,
            existeEnClientes: false,
            out var errInterno);
        Assert.False(okInterno);
        Assert.Contains("usuario interno", errInterno);

        bool okDuplicado = ClientesController.ValidarDisponibilidadCorreo(
            "cxp@grupoindustrial.mx",
            existeEnUsuariosInternos: false,
            existeEnClientes: true,
            out var errDuplicado);
        Assert.False(okDuplicado);
        Assert.Contains("otro cliente", errDuplicado);

        bool okDisponible = ClientesController.ValidarDisponibilidadCorreo(
            "tesoreria@nuevo-cliente.mx",
            existeEnUsuariosInternos: false,
            existeEnClientes: false,
            out var errVacio);
        Assert.True(okDisponible);
        Assert.Equal("", errVacio);
    }
}
