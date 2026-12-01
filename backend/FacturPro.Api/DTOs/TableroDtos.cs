namespace FacturPro.Api.DTOs;

public record Indicadores(decimal Ventas, decimal Cobranza, decimal Pendiente, int Timbrados);

public record FacturaReporte(string Folio, string? Uuid, string Cliente, string Rfc, DateTime Fecha, decimal Total, decimal Saldo, string Estado);

public record TableroResponse(Indicadores Indicadores, List<FacturaReporte> Facturas);
