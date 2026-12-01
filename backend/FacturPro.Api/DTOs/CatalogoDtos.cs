namespace FacturPro.Api.DTOs;

public record SerieDto(int Id, string Serie, string? Descripcion, int SiguienteFolio);

public record ClienteDto(int Id, string Rfc, string RazonSocial, string RegimenFiscal, string CodigoPostal, string Email);

public record ClienteRequest(string Rfc, string RazonSocial, string RegimenFiscal, string CodigoPostal, string Email);

public record ProductoRequest(string ClaveSat, string ClaveUnidad, string Descripcion, decimal PrecioUnitario, decimal TasaIva);

public record ProductoDto(int Id, string ClaveSat, string ClaveUnidad, string Descripcion, decimal PrecioUnitario, decimal TasaIva);
