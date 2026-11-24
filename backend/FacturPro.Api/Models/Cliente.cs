using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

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
}
