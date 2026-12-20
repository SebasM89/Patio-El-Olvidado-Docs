using Microsoft.EntityFrameworkCore;
using PatioElOlvidado.Application.Services;
using PatioElOlvidado.Domain.Entities;
using PatioElOlvidado.Domain.Enums;
using PatioElOlvidado.Infrastructure.Persistence;
using PatioElOlvidado.Infrastructure.Repositories;

namespace PatioElOlvidado.Application.Tests;

public class ProveedorFichaServiceTests
{
    private static (ProveedorFichaService Service, AppDbContext Db, Usuario Admin) CreateSut()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        var db = new AppDbContext(options);

        var rol = new Rol { Nombre = RolesSistema.Admin, Descripcion = "Admin" };
        db.Roles.Add(rol);
        db.SaveChanges();

        var admin = new Usuario
        {
            Nombre = "Admin Patio",
            Email = "admin@test.local",
            PasswordHash = "hash",
            RolId = rol.Id,
            Rol = rol,
            Estado = "Activo"
        };
        db.Usuarios.Add(admin);
        db.SaveChanges();

        var service = new ProveedorFichaService(new ProveedorFichaRepository(db));
        return (service, db, admin);
    }

    private static Proveedor AddProveedor(AppDbContext db, string nombre, bool activo = true)
    {
        var proveedor = new Proveedor
        {
            Nombre = nombre,
            Contacto = "Contacto",
            Telefono = "111",
            Email = "prov@test.local",
            Notas = "Notas",
            Activo = activo
        };
        db.Proveedores.Add(proveedor);
        db.SaveChanges();
        return proveedor;
    }

    private static StockItem AddItem(
        AppDbContext db,
        string nombre,
        bool activo = true,
        int? proveedorId = null)
    {
        var item = new StockItem
        {
            Nombre = nombre,
            Unidad = UnidadStock.Kg,
            CantidadActual = 10,
            StockMinimo = 1,
            Activo = activo,
            ProveedorId = proveedorId,
            Version = new byte[] { 1 }
        };
        db.StockItems.Add(item);
        db.SaveChanges();
        return item;
    }

    private static MovimientoStock AddMovimiento(
        AppDbContext db,
        int stockItemId,
        int usuarioId,
        TipoMovimientoStock tipo,
        decimal cantidad,
        DateTime fechaUtc,
        int? proveedorId = null)
    {
        var movimiento = new MovimientoStock
        {
            StockItemId = stockItemId,
            Tipo = tipo,
            Cantidad = cantidad,
            FechaUtc = fechaUtc,
            RegistradoPorUsuarioId = usuarioId,
            ProveedorId = proveedorId
        };
        db.MovimientosStock.Add(movimiento);
        db.SaveChanges();
        return movimiento;
    }

    [Fact]
    public async Task IdInexistente_DevuelveNull()
    {
        var (service, _, _) = CreateSut();

        var ficha = await service.GetByIdAsync(9999);

        Assert.Null(ficha);
    }

    [Fact]
    public async Task SinAsociaciones_ItemsVacios_YCatalogo()
    {
        var (service, db, _) = CreateSut();
        var proveedor = AddProveedor(db, "Molino Sur");

        var ficha = await service.GetByIdAsync(proveedor.Id);

        Assert.NotNull(ficha);
        Assert.Equal(proveedor.Id, ficha.Id);
        Assert.Equal("Molino Sur", ficha.Nombre);
        Assert.Equal("Contacto", ficha.Contacto);
        Assert.Equal("111", ficha.Telefono);
        Assert.Equal("prov@test.local", ficha.Email);
        Assert.Equal("Notas", ficha.Notas);
        Assert.True(ficha.Activo);
        Assert.Empty(ficha.Items);
    }

    [Fact]
    public async Task UnionHabitualEHistorico_SinDuplicar_SoloIdYNombre()
    {
        var (service, db, admin) = CreateSut();
        var proveedor = AddProveedor(db, "Almacen Central");
        var otro = AddProveedor(db, "Otro");

        var habitual = AddItem(db, "Harina", proveedorId: proveedor.Id);
        var historico = AddItem(db, "Aceite");
        var ambos = AddItem(db, "Azucar", proveedorId: proveedor.Id);
        var inactivo = AddItem(db, "Sal", activo: false);
        var ajeno = AddItem(db, "Tomate", proveedorId: otro.Id);

        var t0 = new DateTime(2026, 12, 1, 10, 0, 0, DateTimeKind.Utc);
        AddMovimiento(db, historico.Id, admin.Id, TipoMovimientoStock.Entrada, 2.5m, t0, proveedor.Id);
        AddMovimiento(db, ambos.Id, admin.Id, TipoMovimientoStock.Entrada, 3m, t0.AddHours(1), proveedor.Id);
        AddMovimiento(db, ambos.Id, admin.Id, TipoMovimientoStock.Entrada, 1.5m, t0.AddHours(2), proveedor.Id);
        AddMovimiento(db, inactivo.Id, admin.Id, TipoMovimientoStock.Entrada, 4m, t0.AddHours(3), proveedor.Id);
        AddMovimiento(db, ajeno.Id, admin.Id, TipoMovimientoStock.Entrada, 9m, t0.AddHours(4), otro.Id);
        AddMovimiento(db, habitual.Id, admin.Id, TipoMovimientoStock.Salida, 1m, t0.AddHours(5));

        var ficha = await service.GetByIdAsync(proveedor.Id);

        Assert.NotNull(ficha);
        Assert.Equal(4, ficha.Items.Count);
        Assert.Equal(new[] { "Aceite", "Azucar", "Harina", "Sal" }, ficha.Items.Select(i => i.Nombre).ToArray());
        Assert.Equal(historico.Id, ficha.Items.Single(i => i.Nombre == "Aceite").StockItemId);
        Assert.DoesNotContain(ficha.Items, i => i.Nombre == "Tomate");
    }

    [Fact]
    public async Task ProveedorInactivo_DevuelveProductosAsociados()
    {
        var (service, db, admin) = CreateSut();
        var proveedor = AddProveedor(db, "Baja", activo: false);
        var item = AddItem(db, "Vino");
        AddMovimiento(
            db,
            item.Id,
            admin.Id,
            TipoMovimientoStock.Entrada,
            6m,
            new DateTime(2026, 12, 5, 15, 0, 0, DateTimeKind.Utc),
            proveedor.Id);

        var ficha = await service.GetByIdAsync(proveedor.Id);

        Assert.NotNull(ficha);
        Assert.False(ficha.Activo);
        Assert.Single(ficha.Items);
        Assert.Equal("Vino", ficha.Items[0].Nombre);
        Assert.Equal(item.Id, ficha.Items[0].StockItemId);
    }

    [Fact]
    public async Task Get_NoEscribeNiRellenaHabitual()
    {
        var (service, db, admin) = CreateSut();
        var proveedor = AddProveedor(db, "Solo Historico");
        var item = AddItem(db, "Queso");
        AddMovimiento(
            db,
            item.Id,
            admin.Id,
            TipoMovimientoStock.Entrada,
            2m,
            DateTime.UtcNow,
            proveedor.Id);

        var proveedoresAntes = await db.Proveedores.CountAsync();
        var itemsAntes = await db.StockItems.CountAsync();
        var movsAntes = await db.MovimientosStock.CountAsync();

        var ficha = await service.GetByIdAsync(proveedor.Id);

        Assert.NotNull(ficha);
        Assert.Single(ficha.Items);
        Assert.Equal("Queso", ficha.Items[0].Nombre);
        Assert.Equal(proveedoresAntes, await db.Proveedores.CountAsync());
        Assert.Equal(itemsAntes, await db.StockItems.CountAsync());
        Assert.Equal(movsAntes, await db.MovimientosStock.CountAsync());

        var recargado = await db.StockItems.AsNoTracking().SingleAsync(s => s.Id == item.Id);
        Assert.Null(recargado.ProveedorId);
        Assert.Equal(10m, recargado.CantidadActual);
    }

    [Fact]
    public void Dto_SoloIdYNombreEnItems_SinInventarioNiPagos()
    {
        var fichaProps = typeof(PatioElOlvidado.Application.DTOs.Proveedores.ProveedorFichaDto)
            .GetProperties()
            .Select(p => p.Name)
            .ToArray();
        var itemProps = typeof(PatioElOlvidado.Application.DTOs.Proveedores.ProveedorFichaItemDto)
            .GetProperties()
            .Select(p => p.Name)
            .ToArray();

        Assert.DoesNotContain(fichaProps, n => n.Equals("Entradas", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(new[] { "StockItemId", "Nombre" }, itemProps);
        Assert.DoesNotContain(itemProps, n => n.Contains("Cantidad", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(itemProps, n => n.Contains("Unidad", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(itemProps, n => n.Contains("Habitual", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(itemProps, n => n.Contains("Activo", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(fichaProps.Concat(itemProps), n => n.Contains("Precio", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(fichaProps.Concat(itemProps), n => n.Contains("Monto", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(fichaProps.Concat(itemProps), n => n.Contains("Pago", StringComparison.OrdinalIgnoreCase));
    }
}
