using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using FacturPro.Api.Utils;

namespace FacturPro.Api.Models;

[Table("productos_servicios")]
public class Producto
{
    [Key]
    [Column("id_producto")]
    public int IdProducto { get; set; }

    [Column("clave_sat")]
    public string ClaveSat { get; set; } = "";

    [Column("clave_unidad")]
    public string ClaveUnidad { get; set; } = "";

    [Column("descripcion")]
    public string Descripcion { get; set; } = "";

    [Column("precio_unitario")]
    public decimal PrecioUnitario { get; set; }

    [Column("tasa_iva")]
    public decimal TasaIva { get; set; }

    [Column("activo")]
    public bool Activo { get; set; }

    [Column("creado_en")]
    public DateTime CreadoEn { get; set; } = TiempoMx.Ahora();
}
