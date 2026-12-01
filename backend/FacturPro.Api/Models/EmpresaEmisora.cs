using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace FacturPro.Api.Models;

[Table("empresa_emisora")]
public class EmpresaEmisora
{
    [Key]
    [Column("id_empresa")]
    public int IdEmpresa { get; set; }

    [Column("rfc")]
    public string Rfc { get; set; } = "";

    [Column("razon_social")]
    public string RazonSocial { get; set; } = "";

    [Column("regimen_fiscal")]
    public string RegimenFiscal { get; set; } = "";

    [Column("codigo_postal")]
    public string CodigoPostal { get; set; } = "";

    [Column("domicilio_fiscal")]
    public string? DomicilioFiscal { get; set; }

    [Column("email_contacto")]
    public string? EmailContacto { get; set; }

    [Column("telefono")]
    public string? Telefono { get; set; }
}
