using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using MiniMarket.Application.Interfaces;
using MiniMarket.Domain.Entities;
using MiniMarket.Domain.Enums;
using MiniMarket.Infrastructure.Identity;
using System.Reflection;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;

namespace MiniMarket.Infrastructure.Persistence
{
    public class AppDbContext : IdentityDbContext<ApplicationUser>, IDataProtectionKeyContext
    {
        private readonly ICurrentTenant _currentTenant;

        public AppDbContext(DbContextOptions<AppDbContext> options, ICurrentTenant currentTenant)
            : base(options)
        {
            _currentTenant = currentTenant;
        }

        // Entidades del Sistema

        public DbSet<Tienda> Tiendas { get; set; }

        public DbSet<Categoria> Categorias { get; set; }

        public DbSet<Producto> Productos { get; set; }

        public DbSet<Suplidor> Suplidores { get; set; }

        public DbSet<Venta> Ventas { get; set; }

        public DbSet<DetalleVenta> DetallesVenta { get; set; }

        public DbSet<Compra> Compras { get; set; }

        public DbSet<DetalleCompra> DetallesCompra { get; set; }

        public DbSet<MovimientoInventario> MovimientosInventario { get; set; }
        public DbSet<Cliente> Clientes { get; set; }
        public DbSet<Abono> Abonos { get; set; }
        public DbSet<Caja> Cajas { get; set; }

        public DbSet<MovimientoCaja> MovimientosCaja { get; set; }

        public DbSet<SecuenciaComprobante> SecuenciasComprobantes { get; set; }

        // Las llaves con que se firman las cookies de sesión
        public DbSet<DataProtectionKey> DataProtectionKeys { get; set; }

        private int? TiendaActual => _currentTenant.TiendaId;

        protected override void OnModelCreating(ModelBuilder builder)
        {
            // 1. Configuración de ASP.NET Core Identity
            base.OnModelCreating(builder);

            // ==========================================
            // 2. PRECISIÓN DE VALORES MONETARIOS
            // ==========================================

            builder.Entity<Producto>()
                .Property(p => p.PrecioVenta)
                .HasPrecision(18, 2);

            builder.Entity<Producto>()
                .Property(p => p.CostoCompra)
                .HasPrecision(18, 2);

            builder.Entity<Venta>()
                .Property(v => v.Total)
                .HasPrecision(18, 2);

            builder.Entity<Venta>()
                .Property(v => v.MontoRecibido)
                .HasPrecision(18, 2);

            builder.Entity<Compra>()
                .Property(c => c.Total)
                .HasPrecision(18, 2);

            builder.Entity<DetalleVenta>()
                .Property(d => d.PrecioUnitario)
                .HasPrecision(18, 2);

            builder.Entity<DetalleVenta>()
                .Property(d => d.Subtotal)
                .HasPrecision(18, 2);

            builder.Entity<DetalleCompra>()
                .Property(d => d.CostoUnitario)
                .HasPrecision(18, 2);

            builder.Entity<DetalleCompra>()
                .Property(d => d.Subtotal)
                .HasPrecision(18, 2);


            // ==========================================
            // 3. ÍNDICES ÚNICOS POR TIENDA
            // ==========================================

            builder.Entity<Producto>()
                .HasIndex(p => new { p.TiendaId, p.Codigo })
                .IsUnique()
                .HasFilter("\"Codigo\" IS NOT NULL");

            builder.Entity<Venta>()
                .HasIndex(v => new { v.TiendaId, v.Numero })
                .IsUnique();

            builder.Entity<Compra>()
                .HasIndex(c => new { c.TiendaId, c.Numero })
                .IsUnique();

            builder.Entity<Categoria>()
                .HasIndex(c => new { c.TiendaId, c.Nombre })
                .IsUnique();


            // ==========================================
            // 4. RELACIONES Y ELIMINACIÓN EN CASCADA
            // ==========================================

            builder.Entity<DetalleVenta>()
                .HasOne(d => d.Venta)
                .WithMany(v => v.Detalles)
                .HasForeignKey(d => d.VentaId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.Entity<DetalleCompra>()
                .HasOne(d => d.Compra)
                .WithMany(c => c.Detalles)
                .HasForeignKey(d => d.CompraId)
                .OnDelete(DeleteBehavior.Cascade);


            // ==========================================
            // 5. RELACIONES CON ELIMINACIÓN RESTRINGIDA
            // ==========================================

            builder.Entity<DetalleVenta>()
                .HasOne(d => d.Producto)
                .WithMany()
                .HasForeignKey(d => d.ProductoId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<DetalleCompra>()
                .HasOne(d => d.Producto)
                .WithMany()
                .HasForeignKey(d => d.ProductoId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<MovimientoInventario>()
                .HasOne(m => m.Producto)
                .WithMany()
                .HasForeignKey(m => m.ProductoId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<Producto>()
                .HasOne(p => p.Categoria)
                .WithMany(c => c.Productos)
                .HasForeignKey(p => p.CategoriaId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<Compra>()
                .HasOne(c => c.Suplidor)
                .WithMany()
                .HasForeignKey(c => c.SuplidorId)
                .OnDelete(DeleteBehavior.Restrict);


            // ==========================================
            // 6. LONGITUDES DE CADENAS
            // ==========================================

            builder.Entity<Tienda>()
                .Property(t => t.Nombre)
                .HasMaxLength(150);

            builder.Entity<Categoria>()
                .Property(c => c.Nombre)
                .HasMaxLength(150);

            builder.Entity<Producto>()
                .Property(p => p.Nombre)
                .HasMaxLength(150);

            builder.Entity<Producto>()
                .Property(p => p.Codigo)
                .HasMaxLength(50);

            builder.Entity<Suplidor>()
                .Property(s => s.Nombre)
                .HasMaxLength(150);

            builder.Entity<Suplidor>()
                .Property(s => s.Telefono)
                .HasMaxLength(30);

            builder.Entity<Suplidor>()
                .Property(s => s.Correo)
                .HasMaxLength(150);

            // ==========================================
            // 7. CAMPOS DE USUARIO Y ENUM
            // ==========================================

            builder.Entity<Venta>()
                .Property(v => v.UsuarioId)
                .HasMaxLength(450)
                .IsRequired();

            builder.Entity<Compra>()
                .Property(c => c.UsuarioId)
                .HasMaxLength(450)
                .IsRequired();

            builder.Entity<Compra>()
                .Property(c => c.NombreSuplidor)
                .HasMaxLength(150);

            builder.Entity<MovimientoInventario>()
                .Property(m => m.UsuarioId)
                .HasMaxLength(450)
                .IsRequired();

            builder.Entity<MovimientoInventario>()
                .Property(m => m.Motivo)
                .HasMaxLength(250);

            builder.Entity<MovimientoInventario>()
                .Property(m => m.Tipo)
                .HasConversion<string>()
                .HasMaxLength(20);

            // Se guarda como texto. Las ventas anteriores a esta columna quedan en Efectivo

            builder.Entity<Venta>()
                .Property(v => v.FormaPago)
                .HasConversion<string>()
                .HasMaxLength(20)
                .HasDefaultValue(FormaPago.Efectivo);

            builder.Entity<Venta>()
                .Property(v => v.UsuarioAnulacionId)
                .HasMaxLength(450);

            builder.Entity<Venta>()
                .Property(v => v.MotivoAnulacion)
                .HasMaxLength(200);

            builder.Entity<ApplicationUser>()
                .Property(u => u.Nombre)
                .HasMaxLength(150);

            // ==========================================
            // CLIENTES, FIADO Y ABONOS
            // ==========================================

            builder.Entity<Cliente>(c =>
            {
                c.Property(x => x.Nombre).HasMaxLength(150);
                c.Property(x => x.Telefono).HasMaxLength(30);
                c.Property(x => x.Documento).HasMaxLength(11);
                c.Property(x => x.LimiteCredito).HasPrecision(18, 2);
                c.HasIndex(x => new { x.TiendaId, x.Nombre }).IsUnique();
            });

            builder.Entity<Abono>(a =>
            {
                a.Property(x => x.Monto).HasPrecision(18, 2);
                a.Property(x => x.FormaPago).HasConversion<string>().HasMaxLength(20);
                a.Property(x => x.UsuarioId).HasMaxLength(450).IsRequired();
                a.Property(x => x.UsuarioAnulacionId).HasMaxLength(450);
                a.Property(x => x.MotivoAnulacion).HasMaxLength(200);

                a.HasOne(x => x.Cliente)
                    .WithMany()
                    .HasForeignKey(x => x.ClienteId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            builder.Entity<Venta>()
                .HasOne(v => v.Cliente)
                .WithMany()
                .HasForeignKey(v => v.ClienteId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<DetalleVenta>()
                .Property(d => d.CostoUnitario)
                .HasPrecision(18, 2);

            // ==========================================
            // CAJA
            // ==========================================

            builder.Entity<Caja>(c =>
            {
                c.Property(x => x.MontoInicial).HasPrecision(18, 2);
                c.Property(x => x.MontoContado).HasPrecision(18, 2);
                c.Property(x => x.UsuarioAperturaId).HasMaxLength(450).IsRequired();
                c.Property(x => x.UsuarioCierreId).HasMaxLength(450);
                c.Property(x => x.Nota).HasMaxLength(250);

                // La base de datos no permite dos cajas abiertas en la misma tienda
                c.HasIndex(x => x.TiendaId)
                    .IsUnique()
                    .HasFilter("\"FechaCierre\" IS NULL");
            });

            builder.Entity<MovimientoCaja>(m =>
            {
                m.Property(x => x.Tipo).HasConversion<string>().HasMaxLength(20);
                m.Property(x => x.Monto).HasPrecision(18, 2);
                m.Property(x => x.Concepto).HasMaxLength(250);
                m.Property(x => x.UsuarioId).HasMaxLength(450).IsRequired();

                m.HasOne(x => x.Caja)
                    .WithMany(c => c.Movimientos)
                    .HasForeignKey(x => x.CajaId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            // ==========================================
            // FACTURACIÓN
            // ==========================================

            builder.Entity<Tienda>()
                .Property(t => t.Rnc)
                .HasMaxLength(11);

            // Los productos que ya existen quedan con la tasa general
            builder.Entity<Producto>()
                .Property(p => p.TasaItbis)
                .HasConversion<string>()
                .HasMaxLength(20)
                .HasDefaultValue(TasaItbis.General);

            builder.Entity<DetalleVenta>()
                .Property(d => d.Itbis)
                .HasPrecision(18, 2);

            builder.Entity<Venta>(v =>
            {
                v.Property(x => x.TipoComprobante).HasConversion<string>().HasMaxLength(20);
                v.Property(x => x.Ncf).HasMaxLength(11);
                v.Property(x => x.RncCliente).HasMaxLength(11);
                v.Property(x => x.NombreFiscal).HasMaxLength(150);

                // Un comprobante no se puede repetir en la misma tienda
                v.HasIndex(x => new { x.TiendaId, x.Ncf })
                    .IsUnique()
                    .HasFilter("\"Ncf\" IS NOT NULL");
            });

            builder.Entity<SecuenciaComprobante>(s =>
            {
                s.Property(x => x.Tipo).HasConversion<string>().HasMaxLength(20);
                s.HasIndex(x => new { x.TiendaId, x.Tipo }).IsUnique();
            });

            // ==========================================
            // TEXTOS QUE NO DISTINGUEN MAYÚSCULAS
            // ==========================================

            // Con citext, "arroz" encuentra "Arroz" y no se puede repetir "VÍVERES".
            // es-x-icu ordena en español: la ñ va después de la n
            builder.HasPostgresExtension("citext");

            builder.Entity<Producto>().Property(p => p.Nombre).HasColumnType("citext").UseCollation("es-x-icu");
            builder.Entity<Producto>().Property(p => p.Codigo).HasColumnType("citext");
            builder.Entity<Categoria>().Property(c => c.Nombre).HasColumnType("citext").UseCollation("es-x-icu");
            builder.Entity<Cliente>().Property(c => c.Nombre).HasColumnType("citext").UseCollation("es-x-icu");
            builder.Entity<Suplidor>().Property(s => s.Nombre).HasColumnType("citext").UseCollation("es-x-icu");
            builder.Entity<Suplidor>().Property(s => s.Correo).HasColumnType("citext");

            // ==========================================
            // 8. FILTRO GLOBAL POR TIENDA
            // ==========================================

            foreach (var entityType in builder.Model.GetEntityTypes())
            {
                if (typeof(EntidadDeTienda).IsAssignableFrom(entityType.ClrType))
                {
                    typeof(AppDbContext)
                        .GetMethod(nameof(AplicarFiltroTienda), BindingFlags.NonPublic | BindingFlags.Instance)!
                        .MakeGenericMethod(entityType.ClrType)
                        .Invoke(this, new object[] { builder });
                }
            }
        }

        private void AplicarFiltroTienda<T>(ModelBuilder builder) where T : EntidadDeTienda
        {
            builder.Entity<T>().HasQueryFilter(e => e.TiendaId == TiendaActual);
        }

        public override int SaveChanges(bool acceptAllChangesOnSuccess)
        {
            AplicarTiendaActual();
            return base.SaveChanges(acceptAllChangesOnSuccess);
        }

        public override Task<int> SaveChangesAsync(
            bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
        {
            AplicarTiendaActual();
            return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
        }

        private void AplicarTiendaActual()
        {
            var tienda = _currentTenant.TiendaId;

            foreach (var entry in ChangeTracker.Entries<EntidadDeTienda>())
            {
                if (entry.State == EntityState.Added)
                {
                    if (tienda.HasValue)
                    {
                        entry.Entity.TiendaId = tienda.Value;
                    }
                    else if (entry.Entity.TiendaId == 0)
                    {
                        throw new InvalidOperationException(
                            "No hay una tienda activa para guardar este registro.");
                    }
                }
                else if (entry.State == EntityState.Modified)
                {
                    entry.Property(e => e.TiendaId).IsModified = false;
                }
            }
        }
    }
}