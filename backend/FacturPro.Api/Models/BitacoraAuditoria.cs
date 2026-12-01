using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using FacturPro.Api.Utils;

namespace FacturPro.Api.Models;

[Table("bitacora_auditoria")]
public class BitacoraAuditoria
{
    [Key]
    [Column("id_evento")]
    public long IdEvento { get; set; }

    [Column("id_usuario")]
    public int? IdUsuario { get; set; }

    [Column("actor_resumen")]
    public string? ActorResumen { get; set; }

    [Column("accion")]
    public string Accion { get; set; } = "";

    [Column("entidad")]
    public string Entidad { get; set; } = "";

    [Column("id_registro")]
    public string? IdRegistro { get; set; }

    [Column("detalle")]
    public string? Detalle { get; set; }

    [Column("ip_origen")]
    public string? IpOrigen { get; set; }

    [Column("fecha_evento")]
    public DateTime FechaEvento { get; set; } = TiempoMx.Ahora();
}
