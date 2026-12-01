using FacturPro.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace FacturPro.Api.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<Rol> Roles => Set<Rol>();
    public DbSet<Usuario> Usuarios => Set<Usuario>();
    public DbSet<EmpresaEmisora> Empresas => Set<EmpresaEmisora>();
    public DbSet<BitacoraAuditoria> Bitacora => Set<BitacoraAuditoria>();
    public DbSet<Cliente> Clientes => Set<Cliente>();
    public DbSet<Factura> Facturas => Set<Factura>();
    public DbSet<DetalleFactura> DetallesFactura => Set<DetalleFactura>();
    public DbSet<Producto> Productos => Set<Producto>();
    public DbSet<Serie> Series => Set<Serie>();
    public DbSet<Pago> Pagos => Set<Pago>();
}
