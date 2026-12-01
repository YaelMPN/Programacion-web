using System.Globalization;
using System.Text;
using System.Xml.Linq;
using FacturPro.Api.Models;
using FacturPro.Api.Utils;

namespace FacturPro.Api.Services;

public class ComprobanteDocumentService
{
    private static readonly XNamespace CfdiNs = "http://www.sat.gob.mx/cfd/4";
    private static readonly XNamespace TfdNs = "http://www.sat.gob.mx/TimbreFiscalDigital";
    private static readonly XNamespace XsiNs = "http://www.w3.org/2001/XMLSchema-instance";

    public byte[] GenerarXml(Factura factura, EmpresaEmisora emisor)
    {
        var inv = CultureInfo.InvariantCulture;
        var detalles = ObtenerDetallesSeguros(factura);
        var serieNombre = factura.Serie?.Nombre ?? ExtraerSerie(factura.FolioCompleto);
        var uuid = string.IsNullOrWhiteSpace(factura.UuidFiscal)
            ? "00000000-0000-0000-0000-000000000000"
            : factura.UuidFiscal!;
        var fechaIso = factura.FechaEmision.ToString("yyyy-MM-ddTHH:mm:ss", inv);

        var selloCfd = Convert.ToBase64String(Encoding.UTF8.GetBytes($"SELLO-CFD|{factura.FolioCompleto}|{uuid}|{factura.Total.ToString("0.00", inv)}"));
        var selloSat = Convert.ToBase64String(Encoding.UTF8.GetBytes($"SELLO-SAT|{uuid}|{fechaIso}|SAT970701NN3"));

        var conceptosElement = new XElement(CfdiNs + "Conceptos");
        foreach (var d in detalles)
        {
            var claveSat = string.IsNullOrWhiteSpace(d.Producto?.ClaveSat) ? "81111500" : d.Producto!.ClaveSat;
            var claveUnidad = string.IsNullOrWhiteSpace(d.Producto?.ClaveUnidad) ? "E48" : d.Producto!.ClaveUnidad;
            var baseImpuesto = Math.Max(0m, d.Importe - d.Descuento);

            var impuestosConcepto = new XElement(CfdiNs + "Impuestos");
            var trasladosConcepto = new XElement(CfdiNs + "Traslados",
                new XElement(CfdiNs + "Traslado",
                    new XAttribute("Base", baseImpuesto.ToString("0.00", inv)),
                    new XAttribute("Impuesto", "002"),
                    new XAttribute("TipoFactor", "Tasa"),
                    new XAttribute("TasaOCuota", (d.TasaIva / 100m).ToString("0.000000", inv)),
                    new XAttribute("Importe", d.MontoIva.ToString("0.00", inv))));
            impuestosConcepto.Add(trasladosConcepto);

            if (d.MontoRetencion > 0m || d.TasaRetencion > 0m)
            {
                impuestosConcepto.Add(new XElement(CfdiNs + "Retenciones",
                    new XElement(CfdiNs + "Retencion",
                        new XAttribute("Base", baseImpuesto.ToString("0.00", inv)),
                        new XAttribute("Impuesto", "001"),
                        new XAttribute("TipoFactor", "Tasa"),
                        new XAttribute("TasaOCuota", (d.TasaRetencion / 100m).ToString("0.000000", inv)),
                        new XAttribute("Importe", d.MontoRetencion.ToString("0.00", inv)))));
            }

            var conceptoAttrs = new List<object>
            {
                new XAttribute("ClaveProdServ", claveSat),
                new XAttribute("Cantidad", d.Cantidad.ToString("0.00", inv)),
                new XAttribute("ClaveUnidad", claveUnidad),
                new XAttribute("Descripcion", d.Descripcion),
                new XAttribute("ValorUnitario", d.PrecioUnitario.ToString("0.00", inv)),
                new XAttribute("Importe", d.Importe.ToString("0.00", inv)),
                new XAttribute("ObjetoImp", "02")
            };
            if (d.Descuento > 0m)
                conceptoAttrs.Add(new XAttribute("Descuento", d.Descuento.ToString("0.00", inv)));

            conceptoAttrs.Add(impuestosConcepto);
            conceptosElement.Add(new XElement(CfdiNs + "Concepto", conceptoAttrs));
        }

        var baseGlobal = Math.Max(0m, factura.Subtotal - factura.Descuento);
        var impuestosGlobal = new XElement(CfdiNs + "Impuestos",
            new XAttribute("TotalImpuestosTrasladados", factura.TotalIva.ToString("0.00", inv)));

        if (factura.TotalRetenciones > 0m)
        {
            impuestosGlobal.SetAttributeValue("TotalImpuestosRetenidos", factura.TotalRetenciones.ToString("0.00", inv));
            impuestosGlobal.Add(new XElement(CfdiNs + "Retenciones",
                new XElement(CfdiNs + "Retencion",
                    new XAttribute("Impuesto", "001"),
                    new XAttribute("Importe", factura.TotalRetenciones.ToString("0.00", inv)))));
        }

        impuestosGlobal.Add(new XElement(CfdiNs + "Traslados",
            new XElement(CfdiNs + "Traslado",
                new XAttribute("Base", baseGlobal.ToString("0.00", inv)),
                new XAttribute("Impuesto", "002"),
                new XAttribute("TipoFactor", "Tasa"),
                new XAttribute("TasaOCuota", "0.160000"),
                new XAttribute("Importe", factura.TotalIva.ToString("0.00", inv)))));

        var comprobante = new XElement(CfdiNs + "Comprobante",
            new XAttribute(XNamespace.Xmlns + "cfdi", CfdiNs.NamespaceName),
            new XAttribute(XNamespace.Xmlns + "tfd", TfdNs.NamespaceName),
            new XAttribute(XNamespace.Xmlns + "xsi", XsiNs.NamespaceName),
            new XAttribute(XsiNs + "schemaLocation",
                "http://www.sat.gob.mx/cfd/4 http://www.sat.gob.mx/sitio_internet/cfd/4/cfdv40.xsd " +
                "http://www.sat.gob.mx/TimbreFiscalDigital http://www.sat.gob.mx/sitio_internet/cfd/TimbreFiscalDigital/TimbreFiscalDigitalv11.xsd"),
            new XAttribute("Version", "4.0"),
            new XAttribute("Serie", serieNombre),
            new XAttribute("Folio", factura.Folio.ToString(inv)),
            new XAttribute("Fecha", fechaIso),
            new XAttribute("Sello", selloCfd),
            new XAttribute("FormaPago", factura.FormaPago),
            new XAttribute("NoCertificado", "30001000000500003416"),
            new XAttribute("SubTotal", factura.Subtotal.ToString("0.00", inv)),
            factura.Descuento > 0m ? new XAttribute("Descuento", factura.Descuento.ToString("0.00", inv)) : null,
            new XAttribute("Moneda", string.IsNullOrWhiteSpace(factura.Moneda) ? "MXN" : factura.Moneda),
            new XAttribute("Total", factura.Total.ToString("0.00", inv)),
            new XAttribute("TipoDeComprobante", string.IsNullOrWhiteSpace(factura.TipoComprobante) ? "I" : factura.TipoComprobante),
            new XAttribute("Exportacion", "01"),
            new XAttribute("MetodoPago", factura.MetodoPago),
            new XAttribute("LugarExpedicion", emisor.CodigoPostal),
            new XElement(CfdiNs + "Emisor",
                new XAttribute("Rfc", emisor.Rfc),
                new XAttribute("Nombre", emisor.RazonSocial),
                new XAttribute("RegimenFiscal", emisor.RegimenFiscal)),
            new XElement(CfdiNs + "Receptor",
                new XAttribute("Rfc", factura.Cliente.Rfc),
                new XAttribute("Nombre", factura.Cliente.RazonSocial),
                new XAttribute("DomicilioFiscalReceptor", factura.Cliente.CodigoPostal),
                new XAttribute("RegimenFiscalReceptor", factura.Cliente.RegimenFiscal),
                new XAttribute("UsoCFDI", factura.UsoCfdi)),
            conceptosElement,
            impuestosGlobal,
            new XElement(CfdiNs + "Complemento",
                new XElement(TfdNs + "TimbreFiscalDigital",
                    new XAttribute("Version", "1.1"),
                    new XAttribute("UUID", uuid),
                    new XAttribute("FechaTimbrado", fechaIso),
                    new XAttribute("RfcProvCertif", "SAT970701NN3"),
                    new XAttribute("SelloCFD", selloCfd),
                    new XAttribute("NoCertificadoSAT", "30001000000500003456"),
                    new XAttribute("SelloSAT", selloSat))));

        var doc = new XDocument(new XDeclaration("1.0", "utf-8", null), comprobante);
        using var ms = new MemoryStream();
        using (var writer = new StreamWriter(ms, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false), leaveOpen: true))
        {
            doc.Save(writer);
        }
        return ms.ToArray();
    }

    public byte[] GenerarPdf(Factura factura, EmpresaEmisora emisor)
    {
        var detalles = ObtenerDetallesSeguros(factura);
        var builder = new PdfDocumentBuilder();
        var page = builder.AddPage();

        const double left = 36;
        const double right = 576;
        const double totalWidth = right - left; // 540 pt
        var uuid = string.IsNullOrWhiteSpace(factura.UuidFiscal) ? "SIN-TIMBRAR" : factura.UuidFiscal!;

        // 1. Encabezado corporativo superior
        page.FillRect(left, 718, totalWidth, 46, 0.06, 0.09, 0.16);
        page.DrawText("FACTURPRO WEB — REPRESENTACIÓN IMPRESA DE CFDI 4.0", left + 14, 744, 11.5, bold: true, 1, 1, 1);
        page.DrawText($"Tipo de comprobante: I - Ingreso   |   Lugar de expedición (C.P.): {emisor.CodigoPostal}   |   Moneda: MXN",
            left + 14, 728, 8.2, bold: false, 0.78, 0.84, 0.94);
        page.DrawTextRight($"FOLIO: {factura.FolioCompleto}", right - 14, 744, 11.5, bold: true, 0.58, 0.77, 0.99);
        page.DrawTextRight($"Estatus: {factura.Estado}", right - 14, 728, 8.5, bold: true, 0.65, 0.95, 0.78);

        double cursorY = 706;

        // Banda de Folio Fiscal UUID y Fecha
        page.FillStrokeRect(left, cursorY - 26, totalWidth, 26, 0.96, 0.97, 0.99, 0.82, 0.86, 0.91);
        page.DrawText($"Folio Fiscal (UUID): {uuid}", left + 10, cursorY - 16, 8.5, bold: true, 0.12, 0.16, 0.23);
        page.DrawTextRight($"Emisión CDMX: {factura.FechaEmision:yyyy-MM-dd HH:mm:ss}", right - 10, cursorY - 16, 8.2, bold: false, 0.28, 0.33, 0.41);
        cursorY -= 36;

        // 2. Tarjetas paralelas Emisor y Receptor con salto de línea dinámico (nunca se enciman)
        const double cardWidth = 264;
        const double cardTextWidth = cardWidth - 20; // 244 pt útiles
        var emisorNombreLines = PdfDocumentBuilder.WrapText(emisor.RazonSocial, cardTextWidth, 8.8, bold: true);
        var emisorDomLines = PdfDocumentBuilder.WrapText(
            $"Domicilio: {emisor.DomicilioFiscal ?? "México"} • C.P. {emisor.CodigoPostal}", cardTextWidth, 7.8, bold: false);

        var receptorNombreLines = PdfDocumentBuilder.WrapText(factura.Cliente.RazonSocial, cardTextWidth, 8.8, bold: true);
        var receptorCorreoLines = PdfDocumentBuilder.WrapText(
            $"Correo: {factura.CorreoEnvio ?? factura.Cliente.Email}", cardTextWidth, 7.8, bold: false);

        int maxLineasTarjeta = Math.Max(
            2 + emisorNombreLines.Count + emisorDomLines.Count,
            2 + receptorNombreLines.Count + receptorCorreoLines.Count);
        double cardHeight = 20 + maxLineasTarjeta * 11;

        double cardBottom = cursorY - cardHeight;
        // Caja Emisor
        page.FillStrokeRect(left, cardBottom, cardWidth, cardHeight, 1, 1, 1, 0.82, 0.86, 0.91);
        double ey = cursorY - 13;
        page.DrawText("DATOS DEL EMISOR", left + 10, ey, 7.8, bold: true, 0.11, 0.31, 0.72);
        ey -= 12;
        foreach (var line in emisorNombreLines)
        {
            page.DrawText(line, left + 10, ey, 8.8, bold: true, 0.08, 0.10, 0.15);
            ey -= 10.5;
        }
        page.DrawText($"RFC: {emisor.Rfc}   |   Régimen Fiscal: {emisor.RegimenFiscal}", left + 10, ey, 7.8, bold: false, 0.25, 0.30, 0.38);
        ey -= 10.5;
        foreach (var line in emisorDomLines)
        {
            page.DrawText(line, left + 10, ey, 7.8, bold: false, 0.32, 0.37, 0.45);
            ey -= 10.5;
        }

        // Caja Receptor
        double rxLeft = left + cardWidth + 12;
        page.FillStrokeRect(rxLeft, cardBottom, cardWidth, cardHeight, 1, 1, 1, 0.82, 0.86, 0.91);
        double ry = cursorY - 13;
        page.DrawText("DATOS DEL RECEPTOR", rxLeft + 10, ry, 7.8, bold: true, 0.11, 0.31, 0.72);
        ry -= 12;
        foreach (var line in receptorNombreLines)
        {
            page.DrawText(line, rxLeft + 10, ry, 8.8, bold: true, 0.08, 0.10, 0.15);
            ry -= 10.5;
        }
        page.DrawText($"RFC: {factura.Cliente.Rfc}   |   Régimen: {factura.Cliente.RegimenFiscal}   |   C.P.: {factura.Cliente.CodigoPostal}",
            rxLeft + 10, ry, 7.8, bold: false, 0.25, 0.30, 0.38);
        ry -= 10.5;
        foreach (var line in receptorCorreoLines)
        {
            page.DrawText(line, rxLeft + 10, ry, 7.8, bold: false, 0.32, 0.37, 0.45);
            ry -= 10.5;
        }

        cursorY = cardBottom - 10;

        // 3. Banda de condiciones fiscales de pago y uso CFDI
        page.FillStrokeRect(left, cursorY - 22, totalWidth, 22, 0.96, 0.97, 0.99, 0.82, 0.86, 0.91);
        page.DrawText(
            $"Uso CFDI: {DescripcionUsoCfdi(factura.UsoCfdi)}   |   Método: {factura.MetodoPago}   |   Forma de Pago: {DescripcionFormaPago(factura.FormaPago)}",
            left + 10, cursorY - 14, 7.8, bold: false, 0.15, 0.20, 0.28);
        cursorY -= 32;

        // 4. Tabla de Conceptos con ajuste multilínea en Descripción y columnas numéricas aisladas
        void DibujarEncabezadoTabla(PdfPage p, ref double y)
        {
            p.FillRect(left, y - 20, totalWidth, 20, 0.12, 0.18, 0.29);
            p.DrawText("Clave/Unid.", 40, y - 13, 7.5, bold: true, 1, 1, 1);
            p.DrawText("Descripción del Concepto", 98, y - 13, 7.5, bold: true, 1, 1, 1);
            p.DrawTextRight("Cant.", 310, y - 13, 7.5, bold: true, 1, 1, 1);
            p.DrawTextRight("P. Unitario", 380, y - 13, 7.5, bold: true, 1, 1, 1);
            p.DrawTextRight("Descuento", 438, y - 13, 7.5, bold: true, 1, 1, 1);
            p.DrawTextRight("Impuestos", 502, y - 13, 7.5, bold: true, 1, 1, 1);
            p.DrawTextRight("Importe", 572, y - 13, 7.5, bold: true, 1, 1, 1);
            y -= 20;
        }

        DibujarEncabezadoTabla(page, ref cursorY);

        for (int i = 0; i < detalles.Count; i++)
        {
            var d = detalles[i];
            var claveSat = string.IsNullOrWhiteSpace(d.Producto?.ClaveSat) ? "81111500" : d.Producto!.ClaveSat;
            var unidad = string.IsNullOrWhiteSpace(d.Producto?.ClaveUnidad) ? "E48" : d.Producto!.ClaveUnidad;

            // Ancho estricto de 166 pt (x=98..264) para que jamás invada Cant. (x=272..310)
            var descLines = PdfDocumentBuilder.WrapText(d.Descripcion, 166, 7.8, bold: false);
            var claveLines = new List<string> { claveSat, $"Unid: {unidad}" };
            var taxLines = new List<string> { $"IVA: {MonedaMx.FormatearCorto(d.MontoIva)}" };
            if (d.MontoRetencion > 0m || d.TasaRetencion > 0m)
                taxLines.Add($"Ret: -{MonedaMx.FormatearCorto(d.MontoRetencion)}");

            int rowLineCount = Math.Max(descLines.Count, Math.Max(claveLines.Count, taxLines.Count));
            double rowHeight = Math.Max(22, rowLineCount * 10 + 8);

            if (cursorY - rowHeight < 80)
            {
                page = builder.AddPage();
                cursorY = 750;
                DibujarEncabezadoTabla(page, ref cursorY);
            }

            double rowBottom = cursorY - rowHeight;
            if (i % 2 == 1)
                page.FillRect(left, rowBottom, totalWidth, rowHeight, 0.98, 0.985, 0.995);

            page.DrawLine(left, rowBottom, right, rowBottom, 0.88, 0.90, 0.94);

            double textStart = cursorY - 11;
            for (int l = 0; l < claveLines.Count; l++)
                page.DrawText(claveLines[l], 40, textStart - l * 9.5, 7.2, bold: l == 0, 0.22, 0.27, 0.35);

            for (int l = 0; l < descLines.Count; l++)
                page.DrawText(descLines[l], 98, textStart - l * 9.8, 7.8, bold: false, 0.08, 0.11, 0.16);

            page.DrawTextRight(d.Cantidad.ToString("0.##", MonedaMx.Cultura), 310, textStart, 7.8, bold: false, 0.12, 0.15, 0.22);
            page.DrawTextRight(MonedaMx.FormatearCorto(d.PrecioUnitario), 380, textStart, 7.8, bold: false, 0.12, 0.15, 0.22);
            page.DrawTextRight(MonedaMx.FormatearCorto(d.Descuento), 438, textStart, 7.8, bold: false, 0.12, 0.15, 0.22);

            for (int l = 0; l < taxLines.Count; l++)
                page.DrawTextRight(taxLines[l], 502, textStart - l * 9.5, 7.1, bold: false, 0.25, 0.30, 0.38);

            page.DrawTextRight(MonedaMx.FormatearCorto(d.Importe), 572, textStart, 8.0, bold: true, 0.08, 0.11, 0.16);

            cursorY = rowBottom;
        }

        // 5. Resumen de Totales y Sellos Fiscales
        if (cursorY < 200)
        {
            page = builder.AddPage();
            cursorY = 740;
        }

        cursorY -= 14;
        double totalsLeft = 356;
        double totalsWidth = right - totalsLeft; // 220 pt
        double totalsBoxHeight = 96;
        page.FillStrokeRect(totalsLeft, cursorY - totalsBoxHeight, totalsWidth, totalsBoxHeight, 0.97, 0.98, 1.0, 0.80, 0.85, 0.92);

        double ty = cursorY - 14;
        page.DrawText("Subtotal:", totalsLeft + 10, ty, 8.2, bold: false, 0.25, 0.30, 0.38);
        page.DrawTextRight(MonedaMx.Formatear(factura.Subtotal), right - 10, ty, 8.2, bold: true, 0.10, 0.14, 0.20);
        ty -= 14;

        page.DrawText("Descuento:", totalsLeft + 10, ty, 8.2, bold: false, 0.25, 0.30, 0.38);
        page.DrawTextRight($"-{MonedaMx.Formatear(factura.Descuento)}", right - 10, ty, 8.2, bold: false, 0.72, 0.15, 0.22);
        ty -= 14;

        page.DrawText("IVA Trasladado (16%):", totalsLeft + 10, ty, 8.2, bold: false, 0.25, 0.30, 0.38);
        page.DrawTextRight(MonedaMx.Formatear(factura.TotalIva), right - 10, ty, 8.2, bold: false, 0.10, 0.14, 0.20);
        ty -= 14;

        page.DrawText("Retenciones:", totalsLeft + 10, ty, 8.2, bold: false, 0.25, 0.30, 0.38);
        page.DrawTextRight($"-{MonedaMx.Formatear(factura.TotalRetenciones)}", right - 10, ty, 8.2, bold: false, 0.65, 0.38, 0.05);
        ty -= 8;

        page.DrawLine(totalsLeft + 8, ty, right - 8, ty, 0.75, 0.80, 0.88);
        ty -= 16;
        page.DrawText("TOTAL CFDI:", totalsLeft + 10, ty, 9.5, bold: true, 0.07, 0.24, 0.62);
        page.DrawTextRight(MonedaMx.Formatear(factura.Total), right - 10, ty, 9.8, bold: true, 0.07, 0.24, 0.62);

        // Estado de saldo a la izquierda del cuadro de totales
        page.FillStrokeRect(left, cursorY - 56, 306, 56, 1, 1, 1, 0.84, 0.87, 0.92);
        page.DrawText("RESUMEN DE LIQUIDACIÓN", left + 10, cursorY - 14, 7.8, bold: true, 0.11, 0.31, 0.72);
        page.DrawText($"Estatus actual: {factura.Estado}   |   Saldo pendiente: {MonedaMx.Formatear(factura.SaldoPendiente)}",
            left + 10, cursorY - 28, 8.2, bold: true, 0.15, 0.20, 0.28);
        if (!string.IsNullOrWhiteSpace(factura.MotivoCancelacion))
        {
            var cancelLines = PdfDocumentBuilder.WrapText($"Motivo cancelación: {factura.MotivoCancelacion}", 286, 7.5, false);
            page.DrawText(cancelLines[0], left + 10, cursorY - 42, 7.5, bold: false, 0.72, 0.15, 0.22);
        }
        else
        {
            page.DrawText("Certificado SAT: 30001000000500003456   •   PAC: SAT970701NN3",
                left + 10, cursorY - 42, 7.5, bold: false, 0.38, 0.43, 0.52);
        }

        cursorY -= totalsBoxHeight + 16;

        // Pie de cadena original y sello digital con ajuste automático
        var cadenaOriginal = $"||1.1|{uuid}|{factura.FechaEmision:yyyy-MM-ddTHH:mm:ss}|SAT970701NN3|{emisor.Rfc}|{factura.Cliente.Rfc}|{factura.Total.ToString("0.00", CultureInfo.InvariantCulture)}|00001000000500003456||";
        var cadenaLines = PdfDocumentBuilder.WrapText($"Cadena Original del Complemento de Certificación Digital del SAT: {cadenaOriginal}", totalWidth - 16, 6.8, false);
        page.FillStrokeRect(left, cursorY - 44, totalWidth, 44, 0.97, 0.98, 0.99, 0.85, 0.88, 0.92);
        double cy = cursorY - 12;
        foreach (var line in cadenaLines.Take(2))
        {
            page.DrawText(line, left + 8, cy, 6.8, bold: false, 0.32, 0.37, 0.45);
            cy -= 9.5;
        }
        page.DrawText("Este documento es una representación impresa de un CFDI versión 4.0 generada por FacturPro Web.",
            left + 8, cursorY - 37, 7.0, bold: true, 0.22, 0.27, 0.36);

        return builder.Build();
    }

    private static List<DetalleFactura> ObtenerDetallesSeguros(Factura factura)
    {
        if (factura.Detalles != null && factura.Detalles.Count > 0)
            return factura.Detalles;

        return
        [
            new DetalleFactura
            {
                Descripcion = $"Servicios facturados correspondientes al comprobante {factura.FolioCompleto}",
                Cantidad = 1m,
                PrecioUnitario = factura.Subtotal,
                Descuento = factura.Descuento,
                TasaIva = 16m,
                MontoIva = factura.TotalIva,
                TasaRetencion = 0m,
                MontoRetencion = factura.TotalRetenciones,
                Importe = factura.Subtotal
            }
        ];
    }

    private static string ExtraerSerie(string folioCompleto)
    {
        var guion = folioCompleto.IndexOf('-');
        return guion > 0 ? folioCompleto[..guion] : "INV";
    }

    private static string DescripcionUsoCfdi(string clave) => clave switch
    {
        "G01" => "G01 - Adquisición de mercancías",
        "G03" => "G03 - Gastos en general",
        "I04" => "I04 - Equipo de cómputo y accesorios",
        "S01" => "S01 - Sin efectos fiscales",
        "CP01" => "CP01 - Pagos",
        _ => clave
    };

    private static string DescripcionFormaPago(string clave) => clave switch
    {
        "01" => "01 - Efectivo",
        "02" => "02 - Cheque nominativo",
        "03" => "03 - Transferencia electrónica de fondos",
        "04" => "04 - Tarjeta de crédito",
        "28" => "28 - Tarjeta de débito",
        "99" => "99 - Por definir",
        _ => clave
    };

    private sealed class PdfDocumentBuilder
    {
        private readonly List<PdfPage> _pages = new();

        public PdfPage AddPage()
        {
            var p = new PdfPage();
            _pages.Add(p);
            return p;
        }

        public static double MeasureTextWidth(string text, double fontSize, bool bold)
        {
            if (string.IsNullOrEmpty(text)) return 0;
            double width = 0;
            foreach (var ch in text)
            {
                double factor = ch switch
                {
                    ' ' or '.' or ',' or ':' or ';' or '!' or '¡' or '|' or '\'' or 'i' or 'l' or 'í' or 'I' => 0.31,
                    'f' or 'j' or 'r' or 't' or '(' or ')' or '[' or ']' or '-' => 0.37,
                    'm' or 'w' or 'M' or 'W' or '@' or '%' or '&' => 0.82,
                    >= 'A' and <= 'Z' => 0.69,
                    'Á' or 'É' or 'Í' or 'Ó' or 'Ú' or 'Ñ' or 'Ü' => 0.70,
                    _ => 0.57
                };
                width += factor * fontSize;
            }
            return bold ? width * 1.06 : width;
        }

        public static List<string> WrapText(string? rawText, double maxWidthPt, double fontSize, bool bold)
        {
            var limpio = (rawText ?? "").Replace("\r\n", "\n").Replace('\r', '\n').Trim();
            if (limpio.Length == 0)
                return ["—"];

            var resultado = new List<string>();
            foreach (var parrafo in limpio.Split('\n'))
            {
                var palabras = parrafo.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                if (palabras.Length == 0)
                {
                    resultado.Add("");
                    continue;
                }

                var actual = new StringBuilder();
                foreach (var palabra in palabras)
                {
                    // Si una sola palabra continua excede el ancho de la columna, cortarla limpiamente
                    if (MeasureTextWidth(palabra, fontSize, bold) > maxWidthPt)
                    {
                        if (actual.Length > 0)
                        {
                            resultado.Add(actual.ToString());
                            actual.Clear();
                        }

                        var fragmento = new StringBuilder();
                        foreach (var ch in palabra)
                        {
                            fragmento.Append(ch);
                            if (MeasureTextWidth(fragmento.ToString(), fontSize, bold) > maxWidthPt && fragmento.Length > 1)
                            {
                                var ultimo = fragmento[^1];
                                fragmento.Length -= 1;
                                resultado.Add(fragmento.ToString());
                                fragmento.Clear();
                                fragmento.Append(ultimo);
                            }
                        }

                        if (fragmento.Length > 0)
                            actual.Append(fragmento);
                        continue;
                    }

                    var candidato = actual.Length == 0 ? palabra : $"{actual} {palabra}";
                    if (MeasureTextWidth(candidato, fontSize, bold) <= maxWidthPt)
                    {
                        actual.Clear();
                        actual.Append(candidato);
                    }
                    else
                    {
                        resultado.Add(actual.ToString());
                        actual.Clear();
                        actual.Append(palabra);
                    }
                }

                if (actual.Length > 0)
                    resultado.Add(actual.ToString());
            }

            return resultado.Count > 0 ? resultado : ["—"];
        }

        public static string EncodeWinAnsi(string text)
        {
            var sb = new StringBuilder(text.Length + 16);
            sb.Append('(');
            foreach (var ch in text)
            {
                switch (ch)
                {
                    case '\\':
                        sb.Append(@"\\");
                        break;
                    case '(':
                        sb.Append(@"\(");
                        break;
                    case ')':
                        sb.Append(@"\)");
                        break;
                    case '\r':
                    case '\n':
                    case '\t':
                        sb.Append(' ');
                        break;
                    default:
                        if (ch >= 0x20 && ch <= 0x7E)
                        {
                            sb.Append(ch);
                        }
                        else if (TryMapWinAnsiByte(ch, out byte b))
                        {
                            sb.Append('\\');
                            sb.Append(Convert.ToString(b, 8).PadLeft(3, '0'));
                        }
                        else
                        {
                            sb.Append('?');
                        }
                        break;
                }
            }
            sb.Append(')');
            return sb.ToString();
        }

        private static bool TryMapWinAnsiByte(char ch, out byte b)
        {
            // Rango ISO-8859-1 superior (incluye áéíóúÁÉÍÓÚñÑüÜ¡¿°«»±×÷) coincide 1:1 con WinAnsiEncoding
            if (ch >= 0x00A0 && ch <= 0x00FF)
            {
                b = (byte)ch;
                return true;
            }

            b = ch switch
            {
                '€' => 0x80,
                '‘' => 0x91,
                '’' => 0x92,
                '“' => 0x93,
                '”' => 0x94,
                '•' => 0x95,
                '–' => 0x96,
                '—' => 0x97,
                '™' => 0x99,
                _ => (byte)0
            };
            return b != 0;
        }

        public byte[] Build()
        {
            // Objetos:
            // 1: Catalog
            // 2: Pages
            // 3: Font Helvetica (WinAnsiEncoding)
            // 4: Font Helvetica-Bold (WinAnsiEncoding)
            // Por cada página i (0..N-1): PageObj = 5 + i*2, ContentObj = 6 + i*2
            int totalObjects = 4 + _pages.Count * 2;
            var offsets = new long[totalObjects + 1];

            using var ms = new MemoryStream();
            void WriteAscii(string s)
            {
                var bytes = Encoding.ASCII.GetBytes(s);
                ms.Write(bytes, 0, bytes.Length);
            }

            WriteAscii("%PDF-1.4\n%\xE2\xE3\xCF\xD3\n");

            offsets[1] = ms.Position;
            WriteAscii("1 0 obj\n<< /Type /Catalog /Pages 2 0 R >>\nendobj\n");

            var kids = string.Join(" ", Enumerable.Range(0, _pages.Count).Select(i => $"{5 + i * 2} 0 R"));
            offsets[2] = ms.Position;
            WriteAscii($"2 0 obj\n<< /Type /Pages /Kids [ {kids} ] /Count {_pages.Count} >>\nendobj\n");

            offsets[3] = ms.Position;
            WriteAscii("3 0 obj\n<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>\nendobj\n");

            offsets[4] = ms.Position;
            WriteAscii("4 0 obj\n<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica-Bold /Encoding /WinAnsiEncoding >>\nendobj\n");

            for (int i = 0; i < _pages.Count; i++)
            {
                int pageObj = 5 + i * 2;
                int contentObj = 6 + i * 2;
                var streamBytes = Encoding.ASCII.GetBytes(_pages[i].GetStreamContent());

                offsets[pageObj] = ms.Position;
                WriteAscii($"{pageObj} 0 obj\n<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Resources << /Font << /F1 3 0 R /F2 4 0 R >> >> /Contents {contentObj} 0 R >>\nendobj\n");

                offsets[contentObj] = ms.Position;
                WriteAscii($"{contentObj} 0 obj\n<< /Length {streamBytes.Length} >>\nstream\n");
                ms.Write(streamBytes, 0, streamBytes.Length);
                WriteAscii("\nendstream\nendobj\n");
            }

            long xrefPos = ms.Position;
            WriteAscii($"xref\n0 {totalObjects + 1}\n");
            WriteAscii("0000000000 65535 f \r\n");
            for (int id = 1; id <= totalObjects; id++)
            {
                WriteAscii($"{offsets[id].ToString("D10", CultureInfo.InvariantCulture)} 00000 n \r\n");
            }

            WriteAscii($"trailer\n<< /Size {totalObjects + 1} /Root 1 0 R >>\nstartxref\n{xrefPos}\n%%EOF\n");
            return ms.ToArray();
        }
    }

    private sealed class PdfPage
    {
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        private readonly StringBuilder _ops = new();

        public void FillRect(double x, double y, double w, double h, double r, double g, double b)
        {
            _ops.AppendLine($"q {F(r)} {F(g)} {F(b)} rg {F(x)} {F(y)} {F(w)} {F(h)} re f Q");
        }

        public void FillStrokeRect(double x, double y, double w, double h, double fr, double fg, double fb, double sr, double sg, double sb)
        {
            _ops.AppendLine($"q {F(fr)} {F(fg)} {F(fb)} rg {F(sr)} {F(sg)} {F(sb)} RG 0.7 w {F(x)} {F(y)} {F(w)} {F(h)} re B Q");
        }

        public void DrawLine(double x1, double y1, double x2, double y2, double r, double g, double b)
        {
            _ops.AppendLine($"q {F(r)} {F(g)} {F(b)} RG 0.6 w {F(x1)} {F(y1)} m {F(x2)} {F(y2)} l S Q");
        }

        public void DrawText(string text, double x, double y, double size, bool bold, double r, double g, double b)
        {
            var font = bold ? "/F2" : "/F1";
            var encoded = PdfDocumentBuilder.EncodeWinAnsi(text);
            _ops.AppendLine($"BT {font} {F(size)} Tf {F(r)} {F(g)} {F(b)} rg 1 0 0 1 {F(x)} {F(y)} Tm {encoded} Tj ET");
        }

        public void DrawTextRight(string text, double rightX, double y, double size, bool bold, double r, double g, double b)
        {
            double width = PdfDocumentBuilder.MeasureTextWidth(text, size, bold);
            double x = Math.Max(36, rightX - width);
            DrawText(text, x, y, size, bold, r, g, b);
        }

        public string GetStreamContent() => _ops.ToString();

        private static string F(double v) => v.ToString("0.##", Inv);
    }
}
