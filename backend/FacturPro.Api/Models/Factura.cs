using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using FacturPro.Api.Utils;

namespace FacturPro.Api.Models;

[Table("facturas")]
public class Factura
{
    [Key]
    [Column("id_factura")]
    public int IdFactura { get; set; }

    [Column("id_empresa")]
    public int IdEmpresa { get; set; }

    [Column("id_cliente")]
    public int IdCliente { get; set; }

    [Column("id_usuario")]
    public int IdUsuario { get; set; }

    [Column("id_serie")]
    public int IdSerie { get; set; }

    [Column("folio")]
    public int Folio { get; set; }

    [Column("folio_completo")]
    public string FolioCompleto { get; set; } = "";

    [Column("tipo_comprobante")]
    public string TipoComprobante { get; set; } = "I";

    [Column("fecha_emision")]
    public DateTime FechaEmision { get; set; } = TiempoMx.Ahora();

    [Column("moneda")]
    public string Moneda { get; set; } = "MXN";

    [Column("forma_pago")]
    public string FormaPago { get; set; } = "";

    [Column("metodo_pago")]
    public string MetodoPago { get; set; } = "";

    [Column("uso_cfdi")]
    public string UsoCfdi { get; set; } = "";

    [Column("correo_envio")]
    public string? CorreoEnvio { get; set; }

    [Column("subtotal")]
    public decimal Subtotal { get; set; }

    [Column("descuento")]
    public decimal Descuento { get; set; }

    [Column("total_iva")]
    public decimal TotalIva { get; set; }

    [Column("total_retenciones")]
    public decimal TotalRetenciones { get; set; }

    [Column("total")]
    public decimal Total { get; set; }

    [Column("saldo_pendiente")]
    public decimal SaldoPendiente { get; set; }

    [Column("estado")]
    public string Estado { get; set; } = "";

    [Column("uuid_fiscal")]
    public string? UuidFiscal { get; set; }

    [Column("motivo_cancelacion")]
    public string? MotivoCancelacion { get; set; }

    [Column("creado_en")]
    public DateTime CreadoEn { get; set; } = TiempoMx.Ahora();

    [ForeignKey(nameof(IdEmpresa))]
    public EmpresaEmisora? Empresa { get; set; }

    [ForeignKey(nameof(IdSerie))]
    public Serie? Serie { get; set; }

    [ForeignKey(nameof(IdCliente))]
    public Cliente Cliente { get; set; } = null!;

    [ForeignKey(nameof(DetalleFactura.IdFactura))]
    public List<DetalleFactura> Detalles { get; set; } = new();
}
