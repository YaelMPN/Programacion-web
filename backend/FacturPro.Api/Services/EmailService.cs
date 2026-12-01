using System.ComponentModel.DataAnnotations;
using System.Net;
using System.Net.Mail;
using System.Text;
using FacturPro.Api.Models;
using FacturPro.Api.Utils;

namespace FacturPro.Api.Services;

public record ResultadoEnvioCorreo(bool Enviado, string Mensaje);

public class EmailService
{
    private readonly IConfiguration _config;
    private readonly ILogger<EmailService> _logger;

    public EmailService(IConfiguration config, ILogger<EmailService> logger)
    {
        _config = config;
        _logger = logger;
    }

    public async Task<ResultadoEnvioCorreo> EnviarComprobanteAsync(
        Factura factura,
        string? correoDestino,
        byte[] xmlBytes,
        byte[] pdfBytes)
    {
        var destino = (correoDestino ?? "").Trim();
        if (string.IsNullOrEmpty(destino) || !new EmailAddressAttribute().IsValid(destino))
        {
            return new ResultadoEnvioCorreo(false, "Correo destino no válido; XML y PDF disponibles para descarga.");
        }

        var host = (_config["Smtp:Host"] ?? "").Trim();
        var user = (_config["Smtp:User"] ?? "").Trim();
        var password = _config["Smtp:Password"] ?? "";
        var from = (_config["Smtp:From"] ?? user).Trim();

        if (string.IsNullOrEmpty(host) || host.StartsWith("REEMPLAZAR", StringComparison.OrdinalIgnoreCase))
        {
            _logger.LogInformation(
                "Envío SMTP omitido para {Folio}: servidor SMTP no configurado. Comprobantes disponibles en el portal.",
                factura.FolioCompleto);
            return new ResultadoEnvioCorreo(
                false,
                "Envío por correo pendiente (SMTP no configurado); XML y PDF listos para descarga.");
        }

        int port = int.TryParse(_config["Smtp:Port"], out var p) && p > 0 ? p : 587;
        bool enableSsl = !bool.TryParse(_config["Smtp:EnableSsl"], out var ssl) || ssl;
        if (string.IsNullOrEmpty(from))
            from = "facturacion@facturpro.mx";

        try
        {
            using var mensaje = new MailMessage
            {
                From = new MailAddress(from, "FacturPro Web — Facturación CFDI 4.0", Encoding.UTF8),
                Subject = $"Comprobante Fiscal Digital {factura.FolioCompleto} — FacturPro Web",
                SubjectEncoding = Encoding.UTF8,
                BodyEncoding = Encoding.UTF8,
                IsBodyHtml = true,
                Body = $"""
                    <div style="font-family:Segoe UI,Arial,sans-serif;color:#1e293b;max-width:600px">
                      <h2 style="color:#0f172a;margin-bottom:4px">Comprobante CFDI 4.0 Timbrado</h2>
                      <p>Estimado(a) <strong>{WebUtility.HtmlEncode(factura.Cliente.RazonSocial)}</strong>,</p>
                      <p>Adjuntamos los archivos oficiales (<strong>XML</strong> y <strong>PDF</strong>) de su factura electrónica:</p>
                      <ul>
                        <li><strong>Folio:</strong> {WebUtility.HtmlEncode(factura.FolioCompleto)}</li>
                        <li><strong>UUID:</strong> {WebUtility.HtmlEncode(factura.UuidFiscal ?? "")}</li>
                        <li><strong>Fecha de emisión (CDMX):</strong> {factura.FechaEmision:yyyy-MM-dd HH:mm:ss}</li>
                        <li><strong>Total:</strong> {WebUtility.HtmlEncode(MonedaMx.Formatear(factura.Total))}</li>
                      </ul>
                      <p style="font-size:12px;color:#64748b">Generado automáticamente por FacturPro Web.</p>
                    </div>
                    """
            };
            mensaje.To.Add(new MailAddress(destino));

            using var xmlStream = new MemoryStream(xmlBytes);
            using var pdfStream = new MemoryStream(pdfBytes);
            mensaje.Attachments.Add(new Attachment(xmlStream, $"{factura.FolioCompleto}.xml", "application/xml"));
            mensaje.Attachments.Add(new Attachment(pdfStream, $"{factura.FolioCompleto}.pdf", "application/pdf"));

            using var clienteSmtp = new SmtpClient(host, port)
            {
                EnableSsl = enableSsl,
                DeliveryMethod = SmtpDeliveryMethod.Network,
                Timeout = 10000
            };

            if (!string.IsNullOrEmpty(user))
            {
                clienteSmtp.UseDefaultCredentials = false;
                clienteSmtp.Credentials = new NetworkCredential(user, password);
            }

            await clienteSmtp.SendMailAsync(mensaje);
            return new ResultadoEnvioCorreo(true, $"Enviado a {destino}");
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "No fue posible enviar el correo SMTP para {Folio} hacia {Destino}.", factura.FolioCompleto, destino);
            return new ResultadoEnvioCorreo(
                false,
                "No se pudo entregar el correo SMTP en este momento; XML y PDF disponibles para descarga directa.");
        }
    }
}
