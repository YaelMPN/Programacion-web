using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace FacturPro.Api.Models;

[Table("facturas")]
public class Factura
{
    [Key]
    [Column("id_factura")]
    public int IdFactura { get; set; }

    [Column("id_cliente")]
    public int IdCliente { get; set; }

    [Column("folio_completo")]
    public string FolioCompleto { get; set; } = "";

    [Column("uuid_fiscal")]
    public string? UuidFiscal { get; set; }

    [Column("fecha_emision")]
    public DateTime FechaEmision { get; set; }

    [Column("total")]
    public decimal Total { get; set; }

    [Column("saldo_pendiente")]
    public decimal SaldoPendiente { get; set; }

    [Column("estado")]
    public string Estado { get; set; } = "";

    [ForeignKey(nameof(IdCliente))]
    public Cliente Cliente { get; set; } = null!;
}
