using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using FacturPro.Api.Utils;

namespace FacturPro.Api.Models;

[Table("pagos")]
public class Pago
{
    [Key]
    [Column("id_pago")]
    public int IdPago { get; set; }

    [Column("id_factura")]
    public int IdFactura { get; set; }

    [Column("id_usuario")]
    public int IdUsuario { get; set; }

    [Column("fecha_pago")]
    public DateTime FechaPago { get; set; } = TiempoMx.Ahora();

    [Column("monto")]
    public decimal Monto { get; set; }

    [Column("forma_pago")]
    public string FormaPago { get; set; } = "";

    [Column("num_parcialidad")]
    public int NumParcialidad { get; set; }

    [Column("uuid_complemento")]
    public string? UuidComplemento { get; set; }
}
