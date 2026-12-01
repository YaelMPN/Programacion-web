namespace FacturPro.Api.DTOs;

public record ConceptoRequest(int? IdProducto, string Descripcion, decimal Cantidad, decimal PrecioUnitario,
    decimal Descuento, decimal TasaIva, decimal TasaRetencion);

public record EmitirFacturaRequest(int IdSerie, int IdCliente, string UsoCfdi, string FormaPago, string MetodoPago,
    string? CorreoEnvio, List<ConceptoRequest> Conceptos, bool EnviarCorreo = false);

public record FacturaListaDto(int Id, string Folio, string? Uuid, string Cliente, string Rfc, DateTime Fecha,
    decimal Total, decimal Saldo, string Estado);

public record PagoRequest(decimal Monto, string FormaPago);

public record EmitirFacturaResponse(int Id, string Folio, string Uuid, decimal Total, string Estado,
    bool CorreoEnviado = false, string? MensajeCorreo = null);
