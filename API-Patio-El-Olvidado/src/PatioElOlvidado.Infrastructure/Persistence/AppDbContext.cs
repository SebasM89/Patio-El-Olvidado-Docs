using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Metadata.Conventions;
using Microsoft.EntityFrameworkCore.Metadata.Conventions.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using PatioElOlvidado.Domain.Entities;
using PatioElOlvidado.Domain.Enums;

namespace PatioElOlvidado.Infrastructure.Persistence;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }

    public DbSet<Usuario> Usuarios => Set<Usuario>();
    public DbSet<Rol> Roles => Set<Rol>();
    public DbSet<Permiso> Permisos => Set<Permiso>();
    public DbSet<RolPermiso> RolPermisos => Set<RolPermiso>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<PasswordResetToken> PasswordResetTokens => Set<PasswordResetToken>();
    public DbSet<Producto> Productos => Set<Producto>();
    public DbSet<Pedido> Pedidos => Set<Pedido>();
    public DbSet<DetallePedido> DetallePedidos => Set<DetallePedido>();
    public DbSet<Caja> Cajas => Set<Caja>();
    public DbSet<Pago> Pagos => Set<Pago>();
    public DbSet<Cliente> Clientes => Set<Cliente>();
    public DbSet<Empleado> Empleados => Set<Empleado>();
    public DbSet<Puesto> Puestos => Set<Puesto>();
    public DbSet<Fichaje> Fichajes => Set<Fichaje>();
    public DbSet<Liquidacion> Liquidaciones => Set<Liquidacion>();
    public DbSet<Mesa> Mesas => Set<Mesa>();
    public DbSet<Ambiente> Ambientes => Set<Ambiente>();
    public DbSet<Reserva> Reservas => Set<Reserva>();
    public DbSet<ReservaMesa> ReservaMesas => Set<ReservaMesa>();
    public DbSet<Evento> Eventos => Set<Evento>();
    public DbSet<EventoMesa> EventoMesas => Set<EventoMesa>();
    public DbSet<StockItem> StockItems => Set<StockItem>();
    public DbSet<MovimientoStock> MovimientosStock => Set<MovimientoStock>();
    public DbSet<Proveedor> Proveedores => Set<Proveedor>();
    public DbSet<Notificacion> Notificaciones => Set<Notificacion>();
    public DbSet<Promocion> Promociones => Set<Promocion>();
    public DbSet<PromocionProducto> PromocionProductos => Set<PromocionProducto>();
    public DbSet<ClientePromocion> ClientePromociones => Set<ClientePromocion>();
    public DbSet<HistoriaRestaurante> HistoriaRestaurante => Set<HistoriaRestaurante>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Conventions.Replace<ForeignKeyIndexConvention>(services =>
            new HistoriaRestauranteForeignKeyIndexConvention(
                services.GetRequiredService<ProviderConventionSetBuilderDependencies>()));
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Usuario>(entity =>
        {
            entity.ToTable("Usuarios", t =>
            {
                t.HasCheckConstraint(
                    "CK_Usuarios_Estado",
                    "[Estado] IN (N'Activo', N'Inactivo', N'Bloqueado')");
                t.HasCheckConstraint(
                    "CK_Usuarios_AuthProvider",
                    "[AuthProvider] IN (N'Local', N'Google', N'LocalAndGoogle')");
                t.HasCheckConstraint(
                    "CK_Usuarios_Password_PorProvider",
                    "[AuthProvider] NOT IN (N'Local', N'LocalAndGoogle') OR [PasswordHash] IS NOT NULL");
            });
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Nombre).HasMaxLength(100).IsRequired();
            entity.Property(x => x.Email).HasMaxLength(150).IsRequired();
            entity.HasIndex(x => x.Email)
                .IsUnique()
                .HasDatabaseName("UX_Usuarios_Email");
            entity.Property(x => x.PasswordHash).HasMaxLength(255).IsRequired(false);
            entity.Property(x => x.GoogleSub).HasMaxLength(128).IsRequired(false);
            entity.HasIndex(x => x.GoogleSub)
                .IsUnique()
                .HasFilter("[GoogleSub] IS NOT NULL")
                .HasDatabaseName("UX_Usuarios_GoogleSub");
            entity.Property(x => x.AuthProvider)
                .HasMaxLength(20)
                .IsRequired()
                .HasDefaultValue("Local");
            entity.Property(x => x.Estado)
                .HasMaxLength(30)
                .IsRequired()
                .HasDefaultValue("Activo");
            entity.Property(x => x.UltimoAcceso).HasColumnType("datetime2");
            // Sin HasDefaultValue: EF trata 0 como CLR default y omite la columna en el INSERT.
            // Si la base no tiene DEFAULT, entra NULL y falla. El DBA mantiene el DEFAULT en SQL.
            entity.Property(x => x.IntentosFallidos)
                .IsRequired();
            entity.Property(x => x.BloqueadoHasta).HasColumnType("datetime2");
            entity.HasIndex(x => x.RolId).HasDatabaseName("IX_Usuarios_RolId");
            entity.HasIndex(x => x.Estado).HasDatabaseName("IX_Usuarios_Estado");
            entity.HasOne(x => x.Rol)
                .WithMany(x => x.Usuarios)
                .HasForeignKey(x => x.RolId)
                .OnDelete(DeleteBehavior.NoAction)
                .HasConstraintName("FK_Usuarios_Roles");
        });

        modelBuilder.Entity<Rol>(entity =>
        {
            entity.ToTable("Roles");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Nombre).HasMaxLength(50).IsRequired();
            entity.HasIndex(x => x.Nombre).IsUnique();
            entity.Property(x => x.Descripcion).HasMaxLength(200);
        });

        modelBuilder.Entity<Permiso>(entity =>
        {
            entity.ToTable("Permisos");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Codigo).HasMaxLength(80).IsRequired();
            entity.HasIndex(x => x.Codigo).IsUnique();
            entity.Property(x => x.Nombre).HasMaxLength(100).IsRequired();
            entity.Property(x => x.Descripcion).HasMaxLength(200);
        });

        modelBuilder.Entity<RolPermiso>(entity =>
        {
            entity.ToTable("RolPermisos");
            entity.HasKey(x => new { x.RolId, x.PermisoId });
            entity.HasOne(x => x.Rol)
                .WithMany(x => x.RolPermisos)
                .HasForeignKey(x => x.RolId);
            entity.HasOne(x => x.Permiso)
                .WithMany(x => x.RolPermisos)
                .HasForeignKey(x => x.PermisoId);
        });

        modelBuilder.Entity<RefreshToken>(entity =>
        {
            entity.ToTable("RefreshTokens");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Token).HasMaxLength(500).IsRequired();
            entity.HasIndex(x => x.Token).IsUnique();
            entity.Property(x => x.ReplacedByToken).HasMaxLength(500);
            entity.HasOne(x => x.Usuario)
                .WithMany(x => x.RefreshTokens)
                .HasForeignKey(x => x.UsuarioId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<PasswordResetToken>(entity =>
        {
            entity.ToTable("PasswordResetTokens");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Token).HasMaxLength(500).IsRequired();
            entity.HasIndex(x => x.Token).IsUnique();
            entity.HasOne(x => x.Usuario)
                .WithMany(x => x.PasswordResetTokens)
                .HasForeignKey(x => x.UsuarioId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Producto>(entity =>
        {
            entity.ToTable("Productos");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Nombre).HasMaxLength(100).IsRequired();
            entity.Property(x => x.Descripcion).HasMaxLength(500);
            entity.Property(x => x.Precio).HasPrecision(10, 2).IsRequired();
            entity.Property(x => x.Categoria).HasMaxLength(50).IsRequired();
            entity.Property(x => x.Imagen).HasMaxLength(500);
            entity.Property(x => x.Etiquetas).HasMaxLength(300);
            entity.Property(x => x.Activo).IsRequired();
            entity.HasIndex(x => x.Categoria);
            entity.HasIndex(x => x.Nombre);
        });

        modelBuilder.Entity<Cliente>(entity =>
        {
            entity.ToTable("Clientes");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Nombre).HasMaxLength(100).IsRequired();
            entity.Property(x => x.Telefono).HasMaxLength(30).IsRequired();
            entity.Property(x => x.Email).HasMaxLength(150);
            entity.HasIndex(x => x.Email)
                .IsUnique()
                .HasFilter("[Email] IS NOT NULL");
            entity.Property(x => x.Visitas).IsRequired();
            entity.Property(x => x.Activo).IsRequired();
            entity.HasIndex(x => x.Telefono);
            entity.HasIndex(x => x.UsuarioId)
                .IsUnique()
                .HasFilter("[UsuarioId] IS NOT NULL");
            entity.HasOne(x => x.Usuario)
                .WithMany()
                .HasForeignKey(x => x.UsuarioId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<Puesto>(entity =>
        {
            entity.ToTable("Puestos");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Nombre).HasMaxLength(100).IsRequired();
            entity.HasIndex(x => x.Nombre)
                .IsUnique()
                .HasDatabaseName("UX_Puestos_Nombre");
        });

        modelBuilder.Entity<Empleado>(entity =>
        {
            entity.ToTable("Empleados", t =>
            {
                t.HasCheckConstraint("CK_Empleados_TarifaHora", "[TarifaHora] > 0");
                t.HasCheckConstraint("CK_Empleados_HorasTrabajadas", "[HorasTrabajadas] >= 0");
            });
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Nombre).HasMaxLength(100).IsRequired();
            entity.Property(x => x.PuestoId).IsRequired(false);
            entity.Property(x => x.Telefono).HasMaxLength(30);
            entity.Property(x => x.TarifaHora).HasPrecision(10, 2).IsRequired();
            entity.Property(x => x.HorasTrabajadas).HasPrecision(10, 4).IsRequired();
            entity.Property(x => x.Activo).IsRequired();
            entity.HasIndex(x => x.Nombre);
            entity.HasIndex(x => x.UsuarioId)
                .IsUnique()
                .HasFilter("[UsuarioId] IS NOT NULL");
            entity.HasIndex(x => x.PuestoId)
                .HasDatabaseName("IX_Empleados_PuestoId");
            entity.HasOne(x => x.Usuario)
                .WithMany()
                .HasForeignKey(x => x.UsuarioId)
                .OnDelete(DeleteBehavior.SetNull);
            entity.HasOne(x => x.Puesto)
                .WithMany(x => x.Empleados)
                .HasForeignKey(x => x.PuestoId)
                .OnDelete(DeleteBehavior.NoAction)
                .IsRequired(false)
                .HasConstraintName("FK_Empleados_Puestos");
        });

        modelBuilder.Entity<Fichaje>(entity =>
        {
            entity.ToTable("Fichajes", t =>
            {
                t.HasCheckConstraint(
                    "CK_Fichajes_Tipo",
                    "[Tipo] IN (N'Reloj', N'Manual')");
                t.HasCheckConstraint(
                    "CK_Fichajes_ManualCerrado",
                    "[Tipo] <> N'Manual' OR ([SalidaUtc] IS NOT NULL AND [Horas] IS NOT NULL AND [Horas] > 0)");
            });
            entity.HasKey(x => x.Id);
            entity.Property(x => x.EntradaUtc).IsRequired();
            entity.Property(x => x.Horas).HasPrecision(10, 4);
            entity.Property(x => x.Tipo)
                .HasConversion<string>()
                .HasMaxLength(10)
                .IsRequired()
                .HasDefaultValue(FichajeTipo.Reloj);
            entity.HasIndex(x => x.EmpleadoId);
            entity.HasIndex(x => x.EntradaUtc);
            entity.HasOne(x => x.Empleado)
                .WithMany(e => e.Fichajes)
                .HasForeignKey(x => x.EmpleadoId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Liquidacion>(entity =>
        {
            entity.ToTable("Liquidaciones");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.PeriodoDesde).IsRequired();
            entity.Property(x => x.PeriodoHasta).IsRequired();
            entity.Property(x => x.Horas).HasPrecision(10, 4).IsRequired();
            entity.Property(x => x.TarifaHoraSnapshot).HasPrecision(10, 2).IsRequired();
            entity.Property(x => x.Monto).HasPrecision(10, 2).IsRequired();
            entity.Property(x => x.GeneradaEnUtc).IsRequired();
            entity.HasIndex(x => x.EmpleadoId);
            entity.HasOne(x => x.Empleado)
                .WithMany(e => e.Liquidaciones)
                .HasForeignKey(x => x.EmpleadoId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.GeneradaPorUsuario)
                .WithMany()
                .HasForeignKey(x => x.GeneradaPorUsuarioId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Pedido>(entity =>
        {
            entity.ToTable("Pedidos", t =>
            {
                t.HasCheckConstraint(
                    "CK_Pedidos_Estado",
                    "[Estado] IN (N'EnPreparacion', N'Listo', N'Entregado', N'Cobrado', N'Cancelado')");
                t.HasCheckConstraint(
                    "CK_Pedidos_EstadoAntesDeCobrado",
                    "[EstadoAntesDeCobrado] IS NULL OR [EstadoAntesDeCobrado] IN (N'Listo', N'Entregado')");
                t.HasCheckConstraint(
                    "CK_Pedidos_MesaPorTipo",
                    "([Tipo] = N'ParaLlevar' AND [MesaId] IS NULL) OR ([Tipo] = N'Local')");
            });
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Tipo).HasMaxLength(20).IsRequired();
            entity.Property(x => x.Estado).HasMaxLength(30).IsRequired();
            entity.Property(x => x.EstadoAntesDeCobrado).HasMaxLength(30).IsRequired(false);
            entity.Property(x => x.Subtotal).HasPrecision(10, 2).IsRequired();
            entity.Property(x => x.Total).HasPrecision(10, 2).IsRequired();
            entity.Property(x => x.VisitaContabilizada).IsRequired();
            entity.Property(x => x.FechaCreacion).IsRequired();
            entity.Property(x => x.MesaId).IsRequired(false);
            entity.HasIndex(x => x.Estado);
            entity.HasIndex(x => x.FechaCreacion);
            entity.HasIndex(x => x.ClienteId);
            entity.HasIndex(x => x.MesaId)
                .HasFilter("[MesaId] IS NOT NULL")
                .HasDatabaseName("IX_Pedidos_MesaId");
            entity.HasOne(x => x.CreadoPorUsuario)
                .WithMany()
                .HasForeignKey(x => x.CreadoPorUsuarioId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.Cliente)
                .WithMany(c => c.Pedidos)
                .HasForeignKey(x => x.ClienteId)
                .OnDelete(DeleteBehavior.SetNull);
            entity.HasOne(x => x.Mesa)
                .WithMany(x => x.Pedidos)
                .HasForeignKey(x => x.MesaId)
                .OnDelete(DeleteBehavior.NoAction)
                .IsRequired(false)
                .HasConstraintName("FK_Pedidos_Mesas");
            entity.Property(x => x.PromocionId).IsRequired(false);
            entity.HasIndex(x => x.PromocionId)
                .HasFilter("[PromocionId] IS NOT NULL")
                .HasDatabaseName("IX_Pedidos_PromocionId");
            entity.HasOne(x => x.Promocion)
                .WithMany()
                .HasForeignKey(x => x.PromocionId)
                .OnDelete(DeleteBehavior.NoAction)
                .IsRequired(false)
                .HasConstraintName("FK_Pedidos_Promociones");
        });

        modelBuilder.Entity<DetallePedido>(entity =>
        {
            entity.ToTable("DetallePedidos");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Cantidad).IsRequired();
            entity.Property(x => x.PrecioUnitario).HasPrecision(10, 2).IsRequired();
            entity.HasOne(x => x.Pedido)
                .WithMany(x => x.Detalles)
                .HasForeignKey(x => x.PedidoId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(x => x.Producto)
                .WithMany()
                .HasForeignKey(x => x.ProductoId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Caja>(entity =>
        {
            entity.ToTable("Caja");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Fecha).IsRequired();
            entity.HasIndex(x => x.Fecha).IsUnique();
            entity.Property(x => x.TotalEfectivo).HasPrecision(10, 2).IsRequired();
            entity.Property(x => x.TotalTarjeta).HasPrecision(10, 2).IsRequired();
            entity.Property(x => x.TotalTransferencia).HasPrecision(10, 2).IsRequired();
            entity.Ignore(x => x.Total);
        });

        modelBuilder.Entity<Pago>(entity =>
        {
            entity.ToTable("Pagos");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Metodo).HasMaxLength(30).IsRequired();
            entity.Property(x => x.Estado).HasMaxLength(30).IsRequired();
            entity.Property(x => x.Monto).HasPrecision(10, 2).IsRequired();
            entity.Property(x => x.FechaPago).IsRequired();
            entity.HasIndex(x => x.PedidoId);
            entity.HasOne(x => x.Pedido)
                .WithMany(x => x.Pagos)
                .HasForeignKey(x => x.PedidoId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.Caja)
                .WithMany(x => x.Pagos)
                .HasForeignKey(x => x.CajaId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Ambiente>(entity =>
        {
            entity.ToTable("Ambientes", t =>
                t.HasCheckConstraint("CK_Ambientes_CapacidadMaxima", "[CapacidadMaxima] = 100"));
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Nombre).HasMaxLength(100).IsRequired();
            entity.Property(x => x.CapacidadMaxima).IsRequired();
            entity.HasIndex(x => x.Nombre)
                .IsUnique()
                .HasDatabaseName("UX_Ambientes_Nombre");
        });

        modelBuilder.Entity<Mesa>(entity =>
        {
            entity.ToTable("Mesas", t => t.HasCheckConstraint("CK_Mesas_Capacidad", "[Capacidad] > 0"));
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Numero).IsRequired();
            entity.Property(x => x.Capacidad).IsRequired();
            entity.Property(x => x.Ubicacion).HasMaxLength(100);
            entity.Property(x => x.AmbienteId).IsRequired();
            entity.HasIndex(x => x.Numero)
                .IsUnique()
                .HasDatabaseName("IX_Mesas_Numero");
            entity.HasIndex(x => x.AmbienteId)
                .HasDatabaseName("IX_Mesas_AmbienteId");
            entity.HasOne(x => x.Ambiente)
                .WithMany(x => x.Mesas)
                .HasForeignKey(x => x.AmbienteId)
                .OnDelete(DeleteBehavior.NoAction)
                .HasConstraintName("FK_Mesas_Ambientes");
        });

        modelBuilder.Entity<Reserva>(entity =>
        {
            entity.ToTable("Reservas", t =>
            {
                t.HasCheckConstraint("CK_Reservas_HoraFin", "[HoraFin] > [HoraInicio]");
                t.HasCheckConstraint("CK_Reservas_Personas", "[Personas] > 0 AND [Personas] <= 100");
            });
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Fecha).HasColumnType("date").IsRequired();
            entity.Property(x => x.HoraInicio).HasColumnType("time").IsRequired();
            entity.Property(x => x.HoraFin).HasColumnType("time").IsRequired();
            entity.Property(x => x.Personas).IsRequired();
            entity.Property(x => x.Estado)
                .HasConversion<string>()
                .HasMaxLength(30)
                .IsRequired();
            entity.Property(x => x.FechaCreacion)
                .HasDefaultValueSql("SYSUTCDATETIME()")
                .ValueGeneratedOnAdd()
                .IsRequired();
            entity.HasIndex(x => new { x.MesaId, x.Fecha })
                .HasDatabaseName("IX_Reservas_MesaId_Fecha");
            entity.HasIndex(x => x.ClienteId)
                .HasDatabaseName("IX_Reservas_ClienteId");
            entity.HasOne(x => x.Cliente)
                .WithMany()
                .HasForeignKey(x => x.ClienteId)
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("FK_Reservas_Clientes");
            entity.HasOne(x => x.Mesa)
                .WithMany(x => x.Reservas)
                .HasForeignKey(x => x.MesaId)
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("FK_Reservas_Mesas");
            entity.HasOne(x => x.CreadoPorUsuario)
                .WithMany()
                .HasForeignKey(x => x.CreadoPorUsuarioId)
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("FK_Reservas_Usuarios");
        });

        modelBuilder.Entity<ReservaMesa>(entity =>
        {
            entity.ToTable("ReservaMesas");
            entity.HasKey(x => new { x.ReservaId, x.MesaId });
            entity.HasOne(x => x.Reserva)
                .WithMany(x => x.ReservaMesas)
                .HasForeignKey(x => x.ReservaId)
                .OnDelete(DeleteBehavior.Cascade)
                .HasConstraintName("FK_ReservaMesas_Reservas");
            entity.HasOne(x => x.Mesa)
                .WithMany(x => x.ReservaMesas)
                .HasForeignKey(x => x.MesaId)
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("FK_ReservaMesas_Mesas");
            entity.HasIndex(x => x.MesaId)
                .HasDatabaseName("IX_ReservaMesas_MesaId");
        });

        modelBuilder.Entity<Evento>(entity =>
        {
            entity.ToTable("Eventos", t =>
            {
                t.HasCheckConstraint("CK_Eventos_HoraFin", "[HoraFin] > [HoraInicio]");
                t.HasCheckConstraint(
                    "CK_Eventos_Personas",
                    "[Personas] > 0 AND [Personas] <= 100");
                t.HasCheckConstraint(
                    "CK_Eventos_Estado",
                    "[Estado] IN (N'Confirmada', N'Cancelada', N'Finalizada')");
            });
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Fecha).HasColumnType("date").IsRequired();
            entity.Property(x => x.HoraInicio).HasColumnType("time").IsRequired();
            entity.Property(x => x.HoraFin).HasColumnType("time").IsRequired();
            entity.Property(x => x.Personas).IsRequired();
            entity.Property(x => x.Estado)
                .HasConversion<string>()
                .HasMaxLength(30)
                .IsRequired();
            entity.Property(x => x.FechaCreacion)
                .HasDefaultValueSql("SYSUTCDATETIME()")
                .ValueGeneratedOnAdd()
                .IsRequired();
            entity.HasIndex(x => x.Fecha)
                .HasDatabaseName("IX_Eventos_Fecha");
            entity.HasIndex(x => new { x.AmbienteId, x.Fecha })
                .HasDatabaseName("IX_Eventos_AmbienteId_Fecha");
            entity.HasIndex(x => x.ClienteId)
                .HasDatabaseName("IX_Eventos_ClienteId");
            entity.HasOne(x => x.Cliente)
                .WithMany()
                .HasForeignKey(x => x.ClienteId)
                .OnDelete(DeleteBehavior.NoAction)
                .HasConstraintName("FK_Eventos_Clientes");
            entity.HasOne(x => x.Ambiente)
                .WithMany(x => x.Eventos)
                .HasForeignKey(x => x.AmbienteId)
                .OnDelete(DeleteBehavior.NoAction)
                .HasConstraintName("FK_Eventos_Ambientes");
            entity.HasOne(x => x.CreadoPorUsuario)
                .WithMany()
                .HasForeignKey(x => x.CreadoPorUsuarioId)
                .OnDelete(DeleteBehavior.NoAction)
                .HasConstraintName("FK_Eventos_Usuarios");
        });

        modelBuilder.Entity<EventoMesa>(entity =>
        {
            entity.ToTable("EventoMesas");
            entity.HasKey(x => new { x.EventoId, x.MesaId });
            entity.HasOne(x => x.Evento)
                .WithMany(x => x.EventoMesas)
                .HasForeignKey(x => x.EventoId)
                .OnDelete(DeleteBehavior.Cascade)
                .HasConstraintName("FK_EventoMesas_Eventos");
            entity.HasOne(x => x.Mesa)
                .WithMany(x => x.EventoMesas)
                .HasForeignKey(x => x.MesaId)
                .OnDelete(DeleteBehavior.NoAction)
                .HasConstraintName("FK_EventoMesas_Mesas");
            entity.HasIndex(x => x.MesaId)
                .HasDatabaseName("IX_EventoMesas_MesaId");
        });

        modelBuilder.Entity<StockItem>(entity =>
        {
            entity.ToTable("StockItems", t =>
            {
                t.HasCheckConstraint(
                    "CK_StockItems_Unidad",
                    "[Unidad] IN (N'Unidad', N'Kg', N'g', N'L', N'ml', N'Botella', N'Lata', N'Caja', N'Docena', N'Barril')");
                t.HasCheckConstraint("CK_StockItems_CantidadActual", "[CantidadActual] >= 0");
                t.HasCheckConstraint("CK_StockItems_StockMinimo", "[StockMinimo] >= 0");
                t.HasCheckConstraint(
                    "CK_StockItems_PrecioCompra",
                    "[PrecioCompra] IS NULL OR [PrecioCompra] > 0");
            });
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Nombre).HasMaxLength(100).IsRequired();
            entity.Property(x => x.Descripcion).HasMaxLength(300);
            entity.Property(x => x.Unidad)
                .HasConversion<string>()
                .HasMaxLength(10)
                .IsRequired();
            entity.Property(x => x.CantidadActual)
                .HasPrecision(12, 3)
                .HasDefaultValue(0m)
                .IsRequired();
            entity.Property(x => x.StockMinimo)
                .HasPrecision(12, 3)
                .HasDefaultValue(0m)
                .IsRequired();
            entity.Property(x => x.Activo)
                .IsRequired()
                .HasDefaultValue(true);
            entity.Property(x => x.PrecioCompra)
                .HasPrecision(10, 2)
                .IsRequired(false);
            entity.Property(x => x.Version).IsRowVersion();
            entity.HasIndex(x => x.Nombre)
                .IsUnique()
                .HasDatabaseName("UX_StockItems_Nombre");
            entity.HasIndex(x => x.Activo)
                .HasDatabaseName("IX_StockItems_Activo");
            entity.HasIndex(x => x.ProveedorId)
                .HasFilter("[ProveedorId] IS NOT NULL")
                .HasDatabaseName("IX_StockItems_ProveedorId");
            entity.HasOne(x => x.Proveedor)
                .WithMany(x => x.StockItems)
                .HasForeignKey(x => x.ProveedorId)
                .OnDelete(DeleteBehavior.NoAction)
                .HasConstraintName("FK_StockItems_Proveedores");
        });

        modelBuilder.Entity<MovimientoStock>(entity =>
        {
            entity.ToTable("MovimientosStock", t =>
            {
                t.HasCheckConstraint(
                    "CK_MovimientosStock_Tipo",
                    "[Tipo] IN (N'Entrada', N'Salida')");
                t.HasCheckConstraint("CK_MovimientosStock_Cantidad", "[Cantidad] > 0");
                t.HasCheckConstraint(
                    "CK_MovimientosStock_ProveedorSoloEntrada",
                    "[ProveedorId] IS NULL OR [Tipo] = N'Entrada'");
                t.HasCheckConstraint(
                    "CK_MovimientosStock_PrecioCompra",
                    "[PrecioCompra] IS NULL OR [PrecioCompra] > 0");
                t.HasCheckConstraint(
                    "CK_MovimientosStock_PrecioSoloEntrada",
                    "[PrecioCompra] IS NULL OR [Tipo] = N'Entrada'");
            });
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Tipo)
                .HasConversion<string>()
                .HasMaxLength(10)
                .IsRequired();
            entity.Property(x => x.Cantidad)
                .HasPrecision(12, 3)
                .IsRequired();
            entity.Property(x => x.PrecioCompra)
                .HasPrecision(10, 2)
                .IsRequired(false);
            entity.Property(x => x.Motivo).HasMaxLength(200);
            entity.Property(x => x.FechaUtc)
                .HasDefaultValueSql("SYSUTCDATETIME()")
                .ValueGeneratedOnAdd()
                .IsRequired();
            entity.HasIndex(x => new { x.StockItemId, x.FechaUtc })
                .IsDescending(false, true)
                .HasDatabaseName("IX_MovimientosStock_StockItemId_FechaUtc");
            entity.HasIndex(x => x.ProveedorId)
                .HasFilter("[ProveedorId] IS NOT NULL")
                .HasDatabaseName("IX_MovimientosStock_ProveedorId");
            entity.HasOne(x => x.StockItem)
                .WithMany(x => x.Movimientos)
                .HasForeignKey(x => x.StockItemId)
                .OnDelete(DeleteBehavior.NoAction)
                .HasConstraintName("FK_MovimientosStock_StockItems");
            entity.HasOne(x => x.RegistradoPorUsuario)
                .WithMany()
                .HasForeignKey(x => x.RegistradoPorUsuarioId)
                .OnDelete(DeleteBehavior.NoAction)
                .HasConstraintName("FK_MovimientosStock_Usuarios");
            entity.HasOne(x => x.Proveedor)
                .WithMany(x => x.Movimientos)
                .HasForeignKey(x => x.ProveedorId)
                .OnDelete(DeleteBehavior.NoAction)
                .HasConstraintName("FK_MovimientosStock_Proveedores");
        });

        modelBuilder.Entity<Proveedor>(entity =>
        {
            entity.ToTable("Proveedores");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Nombre).HasMaxLength(100).IsRequired();
            entity.Property(x => x.Contacto).HasMaxLength(100);
            entity.Property(x => x.Telefono).HasMaxLength(30);
            entity.Property(x => x.Email).HasMaxLength(150);
            entity.Property(x => x.Notas).HasMaxLength(300);
            entity.Property(x => x.Activo)
                .IsRequired()
                .HasDefaultValue(true);
            entity.HasIndex(x => x.Nombre)
                .IsUnique()
                .HasDatabaseName("UX_Proveedores_Nombre");
            entity.HasIndex(x => x.Activo)
                .HasDatabaseName("IX_Proveedores_Activo");
        });

        modelBuilder.Entity<Notificacion>(entity =>
        {
            entity.ToTable("Notificaciones", t =>
            {
                t.HasCheckConstraint(
                    "CK_Notificaciones_Tipo",
                    "[Tipo] IN (N'StockAlerta')");
            });
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Titulo).HasMaxLength(120).IsRequired();
            entity.Property(x => x.Mensaje).HasMaxLength(500).IsRequired();
            entity.Property(x => x.Tipo)
                .HasConversion<string>()
                .HasMaxLength(20)
                .IsRequired();
            entity.Property(x => x.Leida)
                .IsRequired()
                .HasDefaultValue(false);
            entity.Property(x => x.FechaUtc)
                .HasDefaultValueSql("SYSUTCDATETIME()")
                .ValueGeneratedOnAdd()
                .IsRequired();
            entity.HasIndex(x => new { x.UsuarioId, x.FechaUtc })
                .IsDescending(false, true)
                .HasDatabaseName("IX_Notificaciones_UsuarioId_FechaUtc");
            entity.HasIndex(x => x.UsuarioId)
                .HasFilter("[Leida] = 0")
                .HasDatabaseName("IX_Notificaciones_UsuarioId_NoLeidas");
            entity.HasIndex(x => new { x.UsuarioId, x.MovimientoStockId })
                .IsUnique()
                .HasDatabaseName("UX_Notificaciones_Usuario_Movimiento");
            entity.HasOne(x => x.Usuario)
                .WithMany()
                .HasForeignKey(x => x.UsuarioId)
                .OnDelete(DeleteBehavior.NoAction)
                .HasConstraintName("FK_Notificaciones_Usuarios");
            entity.HasOne(x => x.StockItem)
                .WithMany()
                .HasForeignKey(x => x.StockItemId)
                .OnDelete(DeleteBehavior.NoAction)
                .HasConstraintName("FK_Notificaciones_StockItems");
            entity.HasOne(x => x.MovimientoStock)
                .WithMany()
                .HasForeignKey(x => x.MovimientoStockId)
                .OnDelete(DeleteBehavior.NoAction)
                .HasConstraintName("FK_Notificaciones_MovimientosStock");
        });

        modelBuilder.Entity<Promocion>(entity =>
        {
            entity.ToTable("Promociones", t =>
            {
                t.HasCheckConstraint(
                    "CK_Promociones_Vigencia",
                    "[VigenteHasta] >= [VigenteDesde]");
                t.HasCheckConstraint(
                    "CK_Promociones_Tipo",
                    "[Tipo] IN (N'Comida', N'Bebida', N'Picada', N'Comida y bebida')");
                t.HasCheckConstraint(
                    "CK_Promociones_ComprasCada",
                    "[ComprasCada] >= 1");
                t.HasCheckConstraint(
                    "CK_Promociones_Alcance",
                    "[Alcance] IN (N'Cliente', N'General')");
            });
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Nombre).HasMaxLength(100).IsRequired();
            entity.Property(x => x.Descripcion).HasMaxLength(500).IsRequired();
            entity.Property(x => x.Tipo).HasMaxLength(20).IsRequired();
            entity.Property(x => x.Alcance).HasMaxLength(20).IsRequired().HasDefaultValue(PromocionAlcance.Cliente);
            entity.Property(x => x.ComprasCada).IsRequired();
            entity.Property(x => x.VigenteDesde).HasColumnType("date").IsRequired();
            entity.Property(x => x.VigenteHasta).HasColumnType("date").IsRequired();
            entity.Property(x => x.Activo)
                .IsRequired()
                .HasDefaultValue(true);
            entity.HasIndex(x => new { x.Activo, x.VigenteDesde, x.VigenteHasta })
                .HasDatabaseName("IX_Promociones_Activo_Vigencia");
        });

        modelBuilder.Entity<PromocionProducto>(entity =>
        {
            entity.ToTable("PromocionProductos");
            entity.HasKey(x => new { x.PromocionId, x.ProductoId });
            entity.HasOne(x => x.Promocion)
                .WithMany(x => x.Productos)
                .HasForeignKey(x => x.PromocionId)
                .OnDelete(DeleteBehavior.NoAction)
                .HasConstraintName("FK_PromocionProductos_Promociones");
            entity.HasOne(x => x.Producto)
                .WithMany()
                .HasForeignKey(x => x.ProductoId)
                .OnDelete(DeleteBehavior.NoAction)
                .HasConstraintName("FK_PromocionProductos_Productos");
            entity.HasIndex(x => x.ProductoId)
                .HasDatabaseName("IX_PromocionProductos_ProductoId");
        });

        modelBuilder.Entity<ClientePromocion>(entity =>
        {
            entity.ToTable("ClientePromociones", t =>
            {
                t.HasCheckConstraint(
                    "CK_ClientePromociones_ComprasAlActivar",
                    "[ComprasAlActivar] >= 1");
                t.HasCheckConstraint(
                    "CK_ClientePromociones_Ciclos",
                    "[Ciclos] >= 1");
            });
            entity.HasKey(x => x.Id);
            entity.Property(x => x.ComprasAlActivar).IsRequired();
            entity.Property(x => x.Ciclos).IsRequired();
            entity.Property(x => x.ActivadaUtc).IsRequired();
            entity.Property(x => x.ActualizadaUtc).IsRequired();
            entity.HasIndex(x => new { x.ClienteId, x.PromocionId })
                .IsUnique()
                .HasDatabaseName("UX_ClientePromociones_Cliente_Promocion");
            entity.HasIndex(x => x.PromocionId)
                .HasDatabaseName("IX_ClientePromociones_PromocionId");
            entity.HasOne(x => x.Cliente)
                .WithMany()
                .HasForeignKey(x => x.ClienteId)
                .OnDelete(DeleteBehavior.NoAction)
                .HasConstraintName("FK_ClientePromociones_Clientes");
            entity.HasOne(x => x.Promocion)
                .WithMany()
                .HasForeignKey(x => x.PromocionId)
                .OnDelete(DeleteBehavior.NoAction)
                .HasConstraintName("FK_ClientePromociones_Promociones");
        });

        modelBuilder.Entity<HistoriaRestaurante>(entity =>
        {
            entity.ToTable("HistoriaRestaurante", t =>
            {
                t.HasCheckConstraint(
                    "CK_HistoriaRestaurante_Singleton",
                    "[Id] = 1");
                t.HasCheckConstraint(
                    "CK_HistoriaRestaurante_Titulo",
                    "LEN([Titulo]) BETWEEN 1 AND 120");
                t.HasCheckConstraint(
                    "CK_HistoriaRestaurante_Texto",
                    "LEN([Texto]) BETWEEN 1 AND 4000");
            });
            entity.HasKey(x => x.Id).HasName("PK_HistoriaRestaurante");
            entity.Property(x => x.Id).ValueGeneratedNever();
            entity.Property(x => x.Titulo).HasMaxLength(120).IsRequired();
            entity.Property(x => x.Texto).HasMaxLength(4000).IsRequired();
            entity.Property(x => x.ActualizadoUtc).HasColumnType("datetime2");
            entity.HasOne(x => x.ActualizadoPorUsuario)
                .WithMany()
                .HasForeignKey(x => x.ActualizadoPorUsuarioId)
                .OnDelete(DeleteBehavior.NoAction)
                .IsRequired(false)
                .HasConstraintName("FK_HistoriaRestaurante_Usuarios");
        });
    }
}

/// <summary>
/// EF crea un índice por cada FK. HistoriaRestaurante solo tiene la PK.
/// El resto de las tablas conserva la convención original.
/// </summary>
file sealed class HistoriaRestauranteForeignKeyIndexConvention : ForeignKeyIndexConvention
{
    public HistoriaRestauranteForeignKeyIndexConvention(ProviderConventionSetBuilderDependencies dependencies)
        : base(dependencies)
    {
    }

    protected override IConventionIndex? CreateIndex(
        IReadOnlyList<IConventionProperty> properties,
        bool unique,
        IConventionEntityTypeBuilder entityTypeBuilder)
    {
        if (entityTypeBuilder.Metadata.ClrType == typeof(HistoriaRestaurante))
            return null;

        return base.CreateIndex(properties, unique, entityTypeBuilder);
    }
}
