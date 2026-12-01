using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace FacturPro.Api.Models;

[Table("series_folios")]
public class Serie
{
    [Key]
    [Column("id_serie")]
    public int IdSerie { get; set; }

    [Column("id_empresa")]
    public int IdEmpresa { get; set; }

    [Column("serie")]
    public string Nombre { get; set; } = "";

    [Column("descripcion")]
    public string? Descripcion { get; set; }

    [Column("tipo_comprobante")]
    public string TipoComprobante { get; set; } = "";

    [Column("folio_actual")]
    public int FolioActual { get; set; }

    [Column("activa")]
    public bool Activa { get; set; }
}
