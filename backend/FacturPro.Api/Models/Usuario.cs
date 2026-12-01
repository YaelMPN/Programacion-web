using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Text.Json.Serialization;
using FacturPro.Api.Utils;

namespace FacturPro.Api.Models;

[Table("usuarios")]
public class Usuario
{
    [Key]
    [Column("id_usuario")]
    public int IdUsuario { get; set; }

    [Column("id_rol")]
    public int IdRol { get; set; }

    [Column("nombre_completo")]
    public string NombreCompleto { get; set; } = "";

    [Column("email")]
    public string Email { get; set; } = "";

    [JsonIgnore]
    [Column("password_hash")]
    public string PasswordHash { get; set; } = "";

    [Column("activo")]
    public bool Activo { get; set; }

    [Column("creado_en")]
    public DateTime CreadoEn { get; set; } = TiempoMx.Ahora();

    [ForeignKey(nameof(IdRol))]
    public Rol Rol { get; set; } = null!;
}
