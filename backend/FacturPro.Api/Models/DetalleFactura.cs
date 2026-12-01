using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace FacturPro.Api.Models;

[Table("detalle_factura")]
public class DetalleFactura
{
    [Key]
    [Column("id_detalle")]
    public int IdDetalle { get; set; }

    [Column("id_factura")]
    public int IdFactura { get; set; }

    [Column("id_producto")]
    public int? IdProducto { get; set; }

    [Column("descripcion")]
    public string Descripcion { get; set; } = "";

    [Column("cantidad")]
    public decimal Cantidad { get; set; }

    [Column("precio_unitario")]
    public decimal PrecioUnitario { get; set; }

    [Column("descuento")]
    public decimal Descuento { get; set; }

    [Column("tasa_iva")]
    public decimal TasaIva { get; set; }

    [Column("monto_iva")]
    public decimal MontoIva { get; set; }

    [Column("tasa_retencion")]
    public decimal TasaRetencion { get; set; }

    [Column("monto_retencion")]
    public decimal MontoRetencion { get; set; }

    [Column("importe")]
    public decimal Importe { get; set; }

    [ForeignKey(nameof(IdProducto))]
    public Producto? Producto { get; set; }
}
