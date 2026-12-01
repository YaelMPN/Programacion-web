using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using FacturPro.Api.Utils;

namespace FacturPro.Api.Models;

[Table("clientes")]
public class Cliente
{
    [Key]
    [Column("id_cliente")]
    public int IdCliente { get; set; }

    [Column("rfc")]
    public string Rfc { get; set; } = "";

    [Column("razon_social")]
    public string RazonSocial { get; set; } = "";

    [Column("regimen_fiscal")]
    public string RegimenFiscal { get; set; } = "";

    [Column("codigo_postal")]
    public string CodigoPostal { get; set; } = "";

    [Column("email")]
    public string Email { get; set; } = "";

    [Column("activo")]
    public bool Activo { get; set; }

    [Column("creado_en")]
    public DateTime CreadoEn { get; set; } = TiempoMx.Ahora();
}
