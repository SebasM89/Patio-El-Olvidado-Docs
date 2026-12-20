using System.Reflection;
using Microsoft.EntityFrameworkCore;
using PatioElOlvidado.Application.Common;
using PatioElOlvidado.Application.DTOs.Inventario;
using PatioElOlvidado.Application.Services;
using PatioElOlvidado.Domain.Entities;
using PatioElOlvidado.Domain.Enums;
using PatioElOlvidado.Infrastructure.Persistence;
using PatioElOlvidado.Infrastructure.Repositories;

namespace PatioElOlvidado.Application.Tests;

public class InventarioServiceTests
{
    private static (InventarioService Service, AppDbContext Db, Usuario Admin, Proveedor Proveedor) CreateSut()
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
            Nombre = "Admin Test",
            Email = "admin@test.local",
            PasswordHash = "hash",
            RolId = rol.Id,
            Estado = "Activo"
        };
        db.Usuarios.Add(admin);
        var proveedor = new Proveedor { Nombre = "Proveedor base", Activo = true };
        db.Proveedores.Add(proveedor);
        db.SaveChanges();

        var service = new InventarioService(
            new StockItemRepository(db),
            new MovimientoStockRepository(db),
            new UsuarioRepository(db),
            new UnitOfWork(db),
            new ProveedorRepository(db),
            new NotificacionRepository(db));

        return (service, db, admin, proveedor);
    }

    [Fact]
    public async Task Alta_AceptaUnidadesDeBar()
    {
        var (service, _, admin, proveedorBase) = CreateSut();

        var botella = await service.CreateAsync(Item("Fernet", "Botella", proveedorBase.Id, cantidadInicial: 8, stockMinimo: 4), admin.Id);
        var mililitros = await service.CreateAsync(Item("Jarabe", "ml", proveedorBase.Id, cantidadInicial: 750, stockMinimo: 200), admin.Id);
        var barril = await service.CreateAsync(Item("Cerveza barril", "Barril", proveedorBase.Id, cantidadInicial: 2, stockMinimo: 1), admin.Id);

        Assert.Equal("Botella", botella.Unidad);
        Assert.Equal("ml", mililitros.Unidad);
        Assert.Equal("Barril", barril.Unidad);
    }

    [Fact]
    public async Task AltaConCantidadInicial_InsertaEntradaYSaldo()
    {
        var (service, db, admin, proveedorBase) = CreateSut();

        var dto = await service.CreateAsync(new CreateStockItemRequest
        {
            Nombre = " Harina ",
            Descripcion = "Común",
            Unidad = "Kg",
            StockMinimo = 1,
            CantidadInicial = 2,
            Activo = true,
            ProveedorId = proveedorBase.Id,
            PrecioCompra = 10.50m
        }, admin.Id);

        Assert.Equal("Harina", dto.Nombre);
        Assert.Equal("Kg", dto.Unidad);
        Assert.Equal(2m, dto.CantidadActual);
        Assert.False(dto.EnAlerta);
        Assert.Null(typeof(StockItemDto).GetProperty("Version"));

        var movs = await db.MovimientosStock.ToListAsync();
        Assert.Single(movs);
        Assert.Equal(TipoMovimientoStock.Entrada, movs[0].Tipo);
        Assert.Equal(2m, movs[0].Cantidad);
        Assert.Equal(InventarioService.MotivoAltaInicial, movs[0].Motivo);
        Assert.Equal(admin.Id, movs[0].RegistradoPorUsuarioId);
        Assert.Equal(proveedorBase.Id, movs[0].ProveedorId);
        Assert.Equal(proveedorBase.Id, dto.ProveedorId);
        Assert.Equal(10.50m, dto.PrecioCompra);
        Assert.Equal(10.50m, movs[0].PrecioCompra);
        Assert.Equal(dto.CantidadActual, movs.Where(m => m.Tipo == TipoMovimientoStock.Entrada).Sum(m => m.Cantidad)
            - movs.Where(m => m.Tipo == TipoMovimientoStock.Salida).Sum(m => m.Cantidad));
    }

    [Fact]
    public async Task AltaConProveedorYCantidad_GrabaHabitualYMovimiento()
    {
        var (service, db, admin, proveedorBase) = CreateSut();
        var proveedor = new Proveedor { Nombre = "Molino Sur", Activo = true };
        db.Proveedores.Add(proveedor);
        await db.SaveChangesAsync();

        var dto = await service.CreateAsync(new CreateStockItemRequest
        {
            Nombre = "Harina 000",
            Unidad = "Kg",
            StockMinimo = 1,
            CantidadInicial = 4,
            Activo = true,
            ProveedorId = proveedor.Id,
            PrecioCompra = 10.50m
        }, admin.Id);

        Assert.Equal(proveedor.Id, dto.ProveedorId);
        Assert.Equal("Molino Sur", dto.ProveedorNombre);
        Assert.True(dto.ProveedorActivo);

        var stored = await db.StockItems.SingleAsync();
        Assert.Equal(proveedor.Id, stored.ProveedorId);

        var mov = Assert.Single(await db.MovimientosStock.ToListAsync());
        Assert.Equal(InventarioService.MotivoAltaInicial, mov.Motivo);
        Assert.Equal(proveedor.Id, mov.ProveedorId);
        Assert.Empty(await db.Notificaciones.ToListAsync());
    }

    [Fact]
    public async Task AltaCantidadCero_400()
    {
        var (service, db, admin, proveedorBase) = CreateSut();

        var ex = await Assert.ThrowsAsync<AppException>(() => service.CreateAsync(new CreateStockItemRequest
        {
            Nombre = "Tomate",
            Unidad = "Kg",
            CantidadInicial = 0,
            StockMinimo = 1,
            Activo = true,
            ProveedorId = proveedorBase.Id,
            PrecioCompra = 10.50m
        }, admin.Id));

        Assert.Equal(400, ex.StatusCode);
        Assert.Empty(await db.StockItems.ToListAsync());
        Assert.Empty(await db.MovimientosStock.ToListAsync());
    }

    [Fact]
    public async Task Alta_SinCantidadInicialMinimoNoMayorOSinProveedor_400()
    {
        var (service, db, admin, proveedorBase) = CreateSut();

        var sinCantidad = await Assert.ThrowsAsync<AppException>(() => service.CreateAsync(new CreateStockItemRequest
        {
            Nombre = "Sin cantidad",
            Unidad = "Kg",
            StockMinimo = 2,
            Activo = true,
            ProveedorId = proveedorBase.Id,
            PrecioCompra = 10.50m
        }, admin.Id));
        var minimoMayor = await Assert.ThrowsAsync<AppException>(() => service.CreateAsync(new CreateStockItemRequest
        {
            Nombre = "Minimo mayor",
            Unidad = "Kg",
            CantidadInicial = 4,
            StockMinimo = 5,
            Activo = true,
            ProveedorId = proveedorBase.Id,
            PrecioCompra = 10.50m
        }, admin.Id));
        var sinProveedor = await Assert.ThrowsAsync<AppException>(() => service.CreateAsync(new CreateStockItemRequest
        {
            Nombre = "Sin proveedor",
            Unidad = "Kg",
            CantidadInicial = 2,
            StockMinimo = 1,
            Activo = true,
            PrecioCompra = 10.50m
        }, admin.Id));
        var inactivo = await Assert.ThrowsAsync<AppException>(() => service.CreateAsync(new CreateStockItemRequest
        {
            Nombre = "Inactivo",
            Unidad = "Kg",
            CantidadInicial = 2,
            StockMinimo = 1,
            Activo = false,
            ProveedorId = proveedorBase.Id,
            PrecioCompra = 10.50m
        }, admin.Id));

        Assert.Equal(400, sinCantidad.StatusCode);
        Assert.Equal(400, minimoMayor.StatusCode);
        Assert.Equal(400, sinProveedor.StatusCode);
        Assert.Equal(400, inactivo.StatusCode);
        Assert.Empty(await db.StockItems.ToListAsync());

        var igual = await service.CreateAsync(new CreateStockItemRequest
        {
            Nombre = "Minimo igual",
            Unidad = "Kg",
            CantidadInicial = 4,
            StockMinimo = 4,
            Activo = true,
            ProveedorId = proveedorBase.Id,
            PrecioCompra = 10.50m
        }, admin.Id);
        var menor = await service.CreateAsync(new CreateStockItemRequest
        {
            Nombre = "Minimo menor",
            Unidad = "Kg",
            CantidadInicial = 4,
            StockMinimo = 3,
            Activo = true,
            ProveedorId = proveedorBase.Id,
            PrecioCompra = 10.50m
        }, admin.Id);
        Assert.True(igual.EnAlerta);
        Assert.False(menor.EnAlerta);
        Assert.Equal(2, await db.StockItems.CountAsync());
    }

    [Fact]
    public async Task AltaConOtro_GrabaHabitualYMovimiento()
    {
        var (service, db, admin, _) = CreateSut();
        var otro = new Proveedor { Nombre = "Otro", Activo = true };
        db.Proveedores.Add(otro);
        await db.SaveChangesAsync();

        var dto = await service.CreateAsync(new CreateStockItemRequest
        {
            Nombre = "Limon",
            Unidad = "Kg",
            CantidadInicial = 2,
            StockMinimo = 1,
            Activo = true,
            ProveedorId = otro.Id,
            PrecioCompra = 10.50m
        }, admin.Id);

        Assert.Equal(otro.Id, dto.ProveedorId);
        Assert.Equal("Otro", dto.ProveedorNombre);
        var mov = Assert.Single(await db.MovimientosStock.ToListAsync());
        Assert.Equal(otro.Id, mov.ProveedorId);
        Assert.Equal(InventarioService.MotivoAltaInicial, mov.Motivo);
    }

    [Fact]
    public async Task Alta_ProveedorInactivoOInexistente_400()
    {
        var (service, db, admin, proveedorBase) = CreateSut();
        var inactivo = new Proveedor { Nombre = "Baja", Activo = false };
        db.Proveedores.Add(inactivo);
        await db.SaveChangesAsync();

        var exInactivo = await Assert.ThrowsAsync<AppException>(() => service.CreateAsync(
            new CreateStockItemRequest
            {
                Nombre = "Item baja",
                Unidad = "Kg",
                CantidadInicial = 2,
                StockMinimo = 1,
                Activo = true,
                ProveedorId = inactivo.Id,
            PrecioCompra = 10.50m
        },
            admin.Id));
        var exInexistente = await Assert.ThrowsAsync<AppException>(() => service.CreateAsync(
            new CreateStockItemRequest
            {
                Nombre = "Item fantasma",
                Unidad = "Kg",
                CantidadInicial = 2,
                StockMinimo = 1,
                Activo = true,
                ProveedorId = 9999,
            PrecioCompra = 10.50m
        },
            admin.Id));

        Assert.Equal(400, exInactivo.StatusCode);
        Assert.Equal(400, exInexistente.StatusCode);
        Assert.Empty(await db.StockItems.ToListAsync());
    }

    [Fact]
    public async Task Entrada_AumentaSaldo_YResuelveNombre()
    {
        var (service, db, admin, proveedorBase) = CreateSut();
        var creado = await service.CreateAsync(Item("Aceite", "L", proveedorBase.Id, cantidadInicial: 2, stockMinimo: 1), admin.Id);

        var mov = await service.RegistrarMovimientoAsync(creado.Id, new RegistrarMovimientoRequest
        {
            Tipo = "Entrada",
            Cantidad = 3,
            Motivo = "Compra",
            PrecioCompra = 12.00m
        }, admin.Id);

        Assert.Equal("Entrada", mov.Tipo);
        Assert.Equal("Admin Test", mov.RegistradoPorNombre);

        var item = await service.GetByIdAsync(creado.Id);
        Assert.Equal(5m, item!.CantidadActual);
        Assert.False(item.EnAlerta);

        var stored = await db.StockItems.SingleAsync();
        var movs = await db.MovimientosStock.Where(m => m.StockItemId == stored.Id).ToListAsync();
        Assert.Equal(stored.CantidadActual, Saldo(movs));
    }

    [Fact]
    public async Task Entrada_SinProveedor_SumaSaldoYDejaProveedorNulo()
    {
        var (service, db, admin, proveedorBase) = CreateSut();
        var creado = await service.CreateAsync(Item("Arroz", "Kg", proveedorBase.Id, cantidadInicial: 2, stockMinimo: 1), admin.Id);

        var mov = await service.RegistrarMovimientoAsync(creado.Id, new RegistrarMovimientoRequest
        {
            Tipo = "Entrada",
            Cantidad = 5,
            Motivo = "Compra sin proveedor",
            PrecioCompra = 11.25m
        }, admin.Id);

        Assert.Null(mov.ProveedorId);
        Assert.Null(mov.ProveedorNombre);
        Assert.Equal(7m, (await service.GetByIdAsync(creado.Id))!.CantidadActual);

        var stored = await db.MovimientosStock.SingleAsync(m => m.Id == mov.Id);
        Assert.Null(stored.ProveedorId);
    }

    [Fact]
    public async Task Entrada_ConProveedorActivo_SumaSaldoYGuardaFk()
    {
        var (service, db, admin, proveedorBase) = CreateSut();
        var creado = await service.CreateAsync(Item("Fideos", "Kg", proveedorBase.Id, cantidadInicial: 2, stockMinimo: 1), admin.Id);
        var proveedor = new Proveedor { Nombre = "Molino Sur", Activo = true };
        db.Proveedores.Add(proveedor);
        await db.SaveChangesAsync();

        var mov = await service.RegistrarMovimientoAsync(creado.Id, new RegistrarMovimientoRequest
        {
            Tipo = "Entrada",
            Cantidad = 4,
            ProveedorId = proveedor.Id,
            PrecioCompra = 9.80m
        }, admin.Id);

        Assert.Equal(proveedor.Id, mov.ProveedorId);
        Assert.Equal("Molino Sur", mov.ProveedorNombre);
        Assert.Equal(6m, (await service.GetByIdAsync(creado.Id))!.CantidadActual);

        var stored = await db.MovimientosStock.SingleAsync(m => m.Id == mov.Id);
        Assert.Equal(proveedor.Id, stored.ProveedorId);

        proveedor.Nombre = "Molino Norte";
        await db.SaveChangesAsync();

        var listado = await service.ListMovimientosAsync(creado.Id);
        var entrada = Assert.Single(listado, m => m.Id == mov.Id);
        Assert.Equal(proveedor.Id, entrada.ProveedorId);
        Assert.Equal("Molino Norte", entrada.ProveedorNombre);
    }

    [Fact]
    public async Task Salida_ConProveedor_400_SaldoIntacto()
    {
        var (service, db, admin, proveedorBase) = CreateSut();
        var creado = await service.CreateAsync(Item("Aceitunas", "Kg", proveedorBase.Id, cantidadInicial: 8, stockMinimo: 1), admin.Id);
        var proveedor = new Proveedor { Nombre = "Olivares", Activo = true };
        db.Proveedores.Add(proveedor);
        await db.SaveChangesAsync();
        var antes = await db.MovimientosStock.CountAsync();

        var ex = await Assert.ThrowsAsync<AppException>(() => service.RegistrarMovimientoAsync(
            creado.Id,
            new RegistrarMovimientoRequest { Tipo = "Salida", Cantidad = 1, ProveedorId = proveedor.Id },
            admin.Id));

        Assert.Equal(400, ex.StatusCode);
        Assert.Equal(antes, await db.MovimientosStock.CountAsync());
        Assert.Equal(8m, (await db.StockItems.SingleAsync()).CantidadActual);
    }

    [Fact]
    public async Task Entrada_ProveedorInactivoOInexistente_400_SaldoIntacto()
    {
        var (service, db, admin, proveedorBase) = CreateSut();
        var creado = await service.CreateAsync(Item("Yerba", "Kg", proveedorBase.Id, cantidadInicial: 3, stockMinimo: 1), admin.Id);
        var inactivo = new Proveedor { Nombre = "Baja", Activo = false };
        db.Proveedores.Add(inactivo);
        await db.SaveChangesAsync();
        var antes = await db.MovimientosStock.CountAsync();

        var exInactivo = await Assert.ThrowsAsync<AppException>(() => service.RegistrarMovimientoAsync(
            creado.Id,
            new RegistrarMovimientoRequest { Tipo = "Entrada", Cantidad = 2, ProveedorId = inactivo.Id, PrecioCompra = 10.50m },
            admin.Id));
        var exInexistente = await Assert.ThrowsAsync<AppException>(() => service.RegistrarMovimientoAsync(
            creado.Id,
            new RegistrarMovimientoRequest { Tipo = "Entrada", Cantidad = 2, ProveedorId = 9999, PrecioCompra = 10.50m },
            admin.Id));

        Assert.Equal(400, exInactivo.StatusCode);
        Assert.Equal(400, exInexistente.StatusCode);
        Assert.Equal(antes, await db.MovimientosStock.CountAsync());
        Assert.Equal(3m, (await db.StockItems.SingleAsync()).CantidadActual);
    }

    [Fact]
    public async Task Salida_DescuentaSaldo()
    {
        var (service, db, admin, proveedorBase) = CreateSut();
        var creado = await service.CreateAsync(Item("Azucar", "Kg", proveedorBase.Id, cantidadInicial: 10, stockMinimo: 1), admin.Id);

        await service.RegistrarMovimientoAsync(creado.Id, new RegistrarMovimientoRequest
        {
            Tipo = "Salida",
            Cantidad = 4,
            Motivo = "Cocina"
        }, admin.Id);

        var item = await service.GetByIdAsync(creado.Id);
        Assert.Equal(6m, item!.CantidadActual);

        var movs = await db.MovimientosStock.Where(m => m.StockItemId == creado.Id).ToListAsync();
        Assert.Equal(2, movs.Count);
        Assert.Equal(item.CantidadActual, Saldo(movs));
    }

    [Fact]
    public async Task SalidaMayorAlSaldo_400_NoInserta()
    {
        var (service, db, admin, proveedorBase) = CreateSut();
        var creado = await service.CreateAsync(Item("Sal", "Kg", proveedorBase.Id, cantidadInicial: 2, stockMinimo: 1), admin.Id);
        var antes = await db.MovimientosStock.CountAsync();

        var ex = await Assert.ThrowsAsync<AppException>(() => service.RegistrarMovimientoAsync(
            creado.Id,
            new RegistrarMovimientoRequest { Tipo = "Salida", Cantidad = 3 },
            admin.Id));

        Assert.Equal(400, ex.StatusCode);
        Assert.Equal(antes, await db.MovimientosStock.CountAsync());
        var stored = await db.StockItems.SingleAsync();
        Assert.Equal(2m, stored.CantidadActual);
    }

    [Fact]
    public async Task Alerta_CuandoCantidadEsMenorOIgualAlMinimo()
    {
        var (service, _, admin, proveedorBase) = CreateSut();
        var igual = await service.CreateAsync(Item("Igual", "Unidad", proveedorBase.Id, cantidadInicial: 5, stockMinimo: 5), admin.Id);
        var arriba = await service.CreateAsync(Item("Arriba", "Unidad", proveedorBase.Id, cantidadInicial: 6, stockMinimo: 5), admin.Id);

        Assert.True(igual.EnAlerta);
        Assert.False(arriba.EnAlerta);

        var alertas = await service.ListAlertasAsync();
        Assert.Contains(alertas, a => a.Id == igual.Id);
        Assert.DoesNotContain(alertas, a => a.Id == arriba.Id);
    }

    [Fact]
    public async Task Inactivo_NoAceptaMovimientos()
    {
        var (service, db, admin, proveedorBase) = CreateSut();
        var creado = await service.CreateAsync(Item("Levadura", "Unidad", proveedorBase.Id, cantidadInicial: 4, stockMinimo: 4), admin.Id);
        Assert.True(creado.EnAlerta);

        var actualizado = await service.UpdateAsync(creado.Id, new UpdateStockItemRequest
        {
            Nombre = "Levadura",
            StockMinimo = 4,
            Activo = false,
            ProveedorId = creado.ProveedorId
        });

        Assert.False(actualizado.Activo);
        Assert.False(actualizado.EnAlerta);
        Assert.Equal(4m, actualizado.CantidadActual);
        Assert.Equal("Unidad", actualizado.Unidad);

        var antes = await db.MovimientosStock.CountAsync();
        var ex = await Assert.ThrowsAsync<AppException>(() => service.RegistrarMovimientoAsync(
            creado.Id,
            new RegistrarMovimientoRequest { Tipo = "Entrada", Cantidad = 1, PrecioCompra = 10.50m },
            admin.Id));

        Assert.Equal(400, ex.StatusCode);
        Assert.Equal(antes, await db.MovimientosStock.CountAsync());
        Assert.Equal(4m, (await db.StockItems.SingleAsync()).CantidadActual);
    }

    [Fact]
    public async Task AltaYEdicion_StockMinimoCero_400()
    {
        var (service, db, admin, proveedorBase) = CreateSut();

        var alta = await Assert.ThrowsAsync<AppException>(() => service.CreateAsync(
            Item("Sin minimo", "Kg", proveedorBase.Id, cantidadInicial: 2, stockMinimo: 0),
            admin.Id));
        Assert.Equal(400, alta.StatusCode);
        Assert.Empty(await db.StockItems.ToListAsync());

        var creado = await service.CreateAsync(Item("Con minimo", "Kg", proveedorBase.Id, cantidadInicial: 2, stockMinimo: 1), admin.Id);
        var edicion = await Assert.ThrowsAsync<AppException>(() => service.UpdateAsync(creado.Id, new UpdateStockItemRequest
        {
            Nombre = "Con minimo",
            StockMinimo = 0,
            Activo = true
        }));
        Assert.Equal(400, edicion.StatusCode);
        Assert.Equal(1m, (await db.StockItems.SingleAsync()).StockMinimo);
    }

    [Fact]
    public async Task Update_NoCambiaCantidadNiUnidad()
    {
        var (service, db, admin, proveedorBase) = CreateSut();
        var creado = await service.CreateAsync(Item("Miel", "Kg", proveedorBase.Id, cantidadInicial: 8, stockMinimo: 1), admin.Id);

        await service.UpdateAsync(creado.Id, new UpdateStockItemRequest
        {
            Nombre = "Miel pura",
            Descripcion = "Pote",
            StockMinimo = 3,
            Activo = true,
            ProveedorId = creado.ProveedorId
        });

        var stored = await db.StockItems.SingleAsync();
        Assert.Equal("Miel pura", stored.Nombre);
        Assert.Equal(8m, stored.CantidadActual);
        Assert.Equal(UnidadStock.Kg, stored.Unidad);
        Assert.Equal(3m, stored.StockMinimo);
    }

    [Fact]
    public async Task Update_MinimoMayorQueCantidadActual_400_SalvoCantidadCero()
    {
        var (service, db, admin, proveedorBase) = CreateSut();
        var creado = await service.CreateAsync(Item("Miel", "Kg", proveedorBase.Id, cantidadInicial: 8, stockMinimo: 1), admin.Id);

        var ex = await Assert.ThrowsAsync<AppException>(() => service.UpdateAsync(creado.Id, new UpdateStockItemRequest
        {
            Nombre = "Miel",
            StockMinimo = 9,
            Activo = true,
            ProveedorId = creado.ProveedorId
        }));
        Assert.Equal(400, ex.StatusCode);
        Assert.Equal(1m, (await db.StockItems.SingleAsync()).StockMinimo);

        var igual = await service.UpdateAsync(creado.Id, new UpdateStockItemRequest
        {
            Nombre = "Miel",
            StockMinimo = 8,
            Activo = true,
            ProveedorId = creado.ProveedorId
        });
        Assert.Equal(8m, igual.StockMinimo);
        Assert.True(igual.EnAlerta);

        await service.RegistrarMovimientoAsync(creado.Id, new RegistrarMovimientoRequest
        {
            Tipo = "Salida",
            Cantidad = 8
        }, admin.Id);
        var cero = await service.UpdateAsync(creado.Id, new UpdateStockItemRequest
        {
            Nombre = "Miel",
            StockMinimo = 3,
            Activo = true,
            ProveedorId = creado.ProveedorId
        });
        Assert.Equal(0m, cero.CantidadActual);
        Assert.Equal(3m, cero.StockMinimo);
    }

    [Fact]
    public async Task TransicionAAlerta_GeneraAvisoSoloParaAdminsActivos()
    {
        var (service, db, admin, proveedorBase) = CreateSut();
        var rolEmpleado = new Rol { Nombre = RolesSistema.Empleado, Descripcion = "Empleado" };
        var rolCliente = new Rol { Nombre = RolesSistema.Cliente, Descripcion = "Cliente" };
        db.Roles.AddRange(rolEmpleado, rolCliente);
        await db.SaveChangesAsync();

        var adminDos = UsuarioDe(admin.RolId, "Admin Dos", "admin2@test.local", UsuarioEstado.Activo);
        db.Usuarios.AddRange(
            adminDos,
            UsuarioDe(admin.RolId, "Admin Off", "off@test.local", UsuarioEstado.Inactivo),
            UsuarioDe(admin.RolId, "Admin Block", "block@test.local", UsuarioEstado.Bloqueado),
            UsuarioDe(rolEmpleado.Id, "Emi", "emi@test.local", UsuarioEstado.Activo),
            UsuarioDe(rolCliente.Id, "Cli", "cli@test.local", UsuarioEstado.Activo));
        await db.SaveChangesAsync();

        var creado = await service.CreateAsync(Item("Harina", "Kg", proveedorBase.Id, cantidadInicial: 10, stockMinimo: 3), admin.Id);
        Assert.Empty(await db.Notificaciones.ToListAsync());

        var mov = await service.RegistrarMovimientoAsync(creado.Id, new RegistrarMovimientoRequest
        {
            Tipo = "Salida",
            Cantidad = 8
        }, admin.Id);

        var avisos = await db.Notificaciones.OrderBy(n => n.UsuarioId).ToListAsync();
        Assert.Equal(2, avisos.Count);
        Assert.Equal(new[] { admin.Id, adminDos.Id }.OrderBy(id => id), avisos.Select(n => n.UsuarioId).OrderBy(id => id));
        Assert.All(avisos, n =>
        {
            Assert.Equal(InventarioService.TituloStockAlerta, n.Titulo);
            Assert.Equal("Harina quedó con cantidad actual 2 Kg (mínimo 3).", n.Mensaje);
            Assert.Equal(TipoNotificacion.StockAlerta, n.Tipo);
            Assert.False(n.Leida);
            Assert.Null(n.LeidaUtc);
            Assert.Equal(creado.Id, n.StockItemId);
            Assert.Equal(mov.Id, n.MovimientoStockId);
            Assert.True(n.MovimientoStockId > 0);
        });
    }

    [Fact]
    public async Task YaEnAlerta_NoDuplicaAviso()
    {
        var (service, db, admin, proveedorBase) = CreateSut();
        var creado = await service.CreateAsync(Item("Harina", "Kg", proveedorBase.Id, cantidadInicial: 10, stockMinimo: 3), admin.Id);

        await service.RegistrarMovimientoAsync(creado.Id, new RegistrarMovimientoRequest
        {
            Tipo = "Salida",
            Cantidad = 8
        }, admin.Id);
        Assert.Equal(1, await db.Notificaciones.CountAsync());

        await service.RegistrarMovimientoAsync(creado.Id, new RegistrarMovimientoRequest
        {
            Tipo = "Salida",
            Cantidad = 1
        }, admin.Id);

        Assert.Equal(1, await db.Notificaciones.CountAsync());
        var item = await service.GetByIdAsync(creado.Id);
        Assert.True(item!.EnAlerta);
        Assert.Equal(1m, item.CantidadActual);
    }

    [Fact]
    public async Task SalidaRechazadaPorSaldo_NoGeneraAviso()
    {
        var (service, db, admin, proveedorBase) = CreateSut();
        var creado = await service.CreateAsync(Item("Sal", "Kg", proveedorBase.Id, cantidadInicial: 4, stockMinimo: 1), admin.Id);

        var ex = await Assert.ThrowsAsync<AppException>(() => service.RegistrarMovimientoAsync(
            creado.Id,
            new RegistrarMovimientoRequest { Tipo = "Salida", Cantidad = 9 },
            admin.Id));

        Assert.Equal(400, ex.StatusCode);
        Assert.Empty(await db.Notificaciones.ToListAsync());
        Assert.Equal(4m, (await db.StockItems.SingleAsync()).CantidadActual);
    }

    [Fact]
    public async Task EntradaSobreMinimo_AltaYEdicionDeMinimo_NoGeneranAviso()
    {
        var (service, db, admin, proveedorBase) = CreateSut();

        var alta = await service.CreateAsync(Item("Aceite", "L", proveedorBase.Id, cantidadInicial: 5, stockMinimo: 5), admin.Id);
        Assert.True(alta.EnAlerta);
        Assert.Empty(await db.Notificaciones.ToListAsync());

        var arriba = await service.CreateAsync(Item("Arroz", "Kg", proveedorBase.Id, cantidadInicial: 10, stockMinimo: 2), admin.Id);
        Assert.False((await service.GetByIdAsync(arriba.Id))!.EnAlerta);

        await service.UpdateAsync(arriba.Id, new UpdateStockItemRequest
        {
            Nombre = "Arroz",
            StockMinimo = 10,
            Activo = true,
            ProveedorId = arriba.ProveedorId
        });
        Assert.True((await service.GetByIdAsync(arriba.Id))!.EnAlerta);
        Assert.Empty(await db.Notificaciones.ToListAsync());
    }

    [Fact]
    public async Task SinAdminsActivos_ElMovimientoIgualQuedaRegistrado()
    {
        var (service, db, admin, proveedorBase) = CreateSut();
        admin.Estado = UsuarioEstado.Inactivo;
        await db.SaveChangesAsync();

        var creado = await service.CreateAsync(Item("Fideos", "Unidad", proveedorBase.Id, cantidadInicial: 5, stockMinimo: 1), admin.Id);
        var mov = await service.RegistrarMovimientoAsync(creado.Id, new RegistrarMovimientoRequest
        {
            Tipo = "Salida",
            Cantidad = 5
        }, admin.Id);

        Assert.Equal(0m, (await service.GetByIdAsync(creado.Id))!.CantidadActual);
        Assert.True(mov.Id > 0);
        Assert.Empty(await db.Notificaciones.ToListAsync());
    }

    [Fact]
    public void Dtos_NoExponenVersion()
    {
        Assert.Null(typeof(StockItemDto).GetProperty("Version"));
        Assert.Null(typeof(MovimientoStockDto).GetProperty("Version"));
        Assert.Null(typeof(UpdateStockItemRequest).GetProperty("CantidadActual"));
        Assert.Null(typeof(UpdateStockItemRequest).GetProperty("Unidad"));
        Assert.Null(typeof(UpdateStockItemRequest).GetProperty("CantidadInicial"));
        Assert.NotNull(typeof(StockItemDto).GetProperty("ProveedorId"));
        Assert.NotNull(typeof(StockItemDto).GetProperty("ProveedorNombre"));
        Assert.NotNull(typeof(StockItemDto).GetProperty("ProveedorActivo"));
        Assert.NotNull(typeof(StockItemDto).GetProperty("UltimoProveedorEntradaId"));
        Assert.NotNull(typeof(StockItemDto).GetProperty("UltimoProveedorEntradaNombre"));
        Assert.NotNull(typeof(StockItemDto).GetProperty("UltimoProveedorEntradaActivo"));
        Assert.NotNull(typeof(CreateStockItemRequest).GetProperty("ProveedorId"));
        Assert.NotNull(typeof(UpdateStockItemRequest).GetProperty("ProveedorId"));
        Assert.NotNull(typeof(StockItemFilterQuery).GetProperty("Unidad"));
        Assert.NotNull(typeof(StockItemDto).GetProperty("PrecioCompra"));
        Assert.NotNull(typeof(MovimientoStockDto).GetProperty("PrecioCompra"));
        Assert.NotNull(typeof(CreateStockItemRequest).GetProperty("PrecioCompra"));
        Assert.NotNull(typeof(RegistrarMovimientoRequest).GetProperty("PrecioCompra"));
        Assert.Null(typeof(UpdateStockItemRequest).GetProperty("PrecioCompra"));
    }

    [Fact]
    public async Task Update_CambiaYLimpiaHabitual_SinReescribirMovimientos()
    {
        var (service, db, admin, proveedorBase) = CreateSut();
        var primero = new Proveedor { Nombre = "Uno", Activo = true };
        var segundo = new Proveedor { Nombre = "Dos", Activo = true };
        db.Proveedores.AddRange(primero, segundo);
        await db.SaveChangesAsync();

        var creado = await service.CreateAsync(new CreateStockItemRequest
        {
            Nombre = "Queso",
            Unidad = "Kg",
            CantidadInicial = 2,
            StockMinimo = 1,
            Activo = true,
            ProveedorId = primero.Id,
            PrecioCompra = 10.50m
        }, admin.Id);

        var actualizado = await service.UpdateAsync(creado.Id, new UpdateStockItemRequest
        {
            Nombre = "Queso",
            StockMinimo = 1,
            Activo = true,
            ProveedorId = segundo.Id
        });

        Assert.Equal(segundo.Id, actualizado.ProveedorId);
        Assert.Equal("Dos", actualizado.ProveedorNombre);
        var mov = Assert.Single(await db.MovimientosStock.ToListAsync());
        Assert.Equal(primero.Id, mov.ProveedorId);

        var limpio = await service.UpdateAsync(creado.Id, new UpdateStockItemRequest
        {
            Nombre = "Queso",
            StockMinimo = 1,
            Activo = true,
            ProveedorId = null
        });
        Assert.Null(limpio.ProveedorId);
        Assert.Null(limpio.ProveedorNombre);
        Assert.Equal(primero.Id, (await db.MovimientosStock.SingleAsync()).ProveedorId);
    }

    [Fact]
    public async Task Update_ReenviarHabitualInactivo_Permitido_CambiarAInactivo_400()
    {
        var (service, db, admin, proveedorBase) = CreateSut();
        var habitual = new Proveedor { Nombre = "Habitual", Activo = true };
        var otroInactivo = new Proveedor { Nombre = "Otro baja", Activo = false };
        db.Proveedores.AddRange(habitual, otroInactivo);
        await db.SaveChangesAsync();

        var creado = await service.CreateAsync(new CreateStockItemRequest
        {
            Nombre = "Crema",
            Unidad = "L",
            CantidadInicial = 2,
            StockMinimo = 1,
            Activo = true,
            ProveedorId = habitual.Id,
            PrecioCompra = 10.50m
        }, admin.Id);

        habitual.Activo = false;
        await db.SaveChangesAsync();

        var reenviado = await service.UpdateAsync(creado.Id, new UpdateStockItemRequest
        {
            Nombre = "Crema",
            StockMinimo = 1,
            Activo = true,
            ProveedorId = habitual.Id
        });
        Assert.Equal(habitual.Id, reenviado.ProveedorId);
        Assert.Equal("Habitual", reenviado.ProveedorNombre);
        Assert.False(reenviado.ProveedorActivo);

        var listado = Assert.Single(await service.ListAsync(new StockItemFilterQuery()));
        Assert.Equal(habitual.Id, listado.ProveedorId);
        Assert.False(listado.ProveedorActivo);

        var ex = await Assert.ThrowsAsync<AppException>(() => service.UpdateAsync(creado.Id, new UpdateStockItemRequest
        {
            Nombre = "Crema",
            StockMinimo = 1,
            Activo = true,
            ProveedorId = otroInactivo.Id
        }));
        Assert.Equal(400, ex.StatusCode);
        Assert.Equal(habitual.Id, (await db.StockItems.SingleAsync()).ProveedorId);
    }

    [Fact]
    public async Task Entrada_BodyNull_NoCopiaHabitual()
    {
        var (service, db, admin, proveedorBase) = CreateSut();
        var proveedor = new Proveedor { Nombre = "Habitual entrada", Activo = true };
        db.Proveedores.Add(proveedor);
        await db.SaveChangesAsync();

        var creado = await service.CreateAsync(new CreateStockItemRequest
        {
            Nombre = "Manteca",
            Unidad = "Kg",
            CantidadInicial = 2,
            StockMinimo = 1,
            Activo = true,
            ProveedorId = proveedor.Id,
            PrecioCompra = 10.50m
        }, admin.Id);

        var mov = await service.RegistrarMovimientoAsync(creado.Id, new RegistrarMovimientoRequest
        {
            Tipo = "Entrada",
            Cantidad = 1,
            ProveedorId = null,
            PrecioCompra = 10.50m
        }, admin.Id);

        Assert.Null(mov.ProveedorId);
        Assert.Equal(proveedor.Id, (await service.GetByIdAsync(creado.Id))!.ProveedorId);
        Assert.Null((await db.MovimientosStock.SingleAsync(m => m.Id == mov.Id)).ProveedorId);
    }

    [Fact]
    public async Task List_Q_MatcheaProveedorHabitualYEntradaHistorica()
    {
        var (service, db, admin, proveedorBase) = CreateSut();
        var almacen = new Proveedor { Nombre = "Almacen Central", Activo = true };
        var otro = new Proveedor { Nombre = "Otro", Activo = true };
        db.Proveedores.AddRange(almacen, otro);
        await db.SaveChangesAsync();

        var conHabitual = await service.CreateAsync(new CreateStockItemRequest
        {
            Nombre = "Harina habitual",
            Unidad = "Kg",
            CantidadInicial = 2,
            StockMinimo = 1,
            Activo = true,
            ProveedorId = almacen.Id,
            PrecioCompra = 10.50m
        }, admin.Id);

        var historico = await service.CreateAsync(Item("Aceite historico", "L", proveedorBase.Id, cantidadInicial: 2, stockMinimo: 1), admin.Id);
        await service.RegistrarMovimientoAsync(historico.Id, new RegistrarMovimientoRequest
        {
            Tipo = "Entrada",
            Cantidad = 2,
            ProveedorId = almacen.Id,
            PrecioCompra = 10.50m
        }, admin.Id);

        await service.CreateAsync(new CreateStockItemRequest
        {
            Nombre = "Sal con otro",
            Descripcion = "Fina",
            Unidad = "Kg",
            CantidadInicial = 2,
            StockMinimo = 1,
            Activo = true,
            ProveedorId = otro.Id,
            PrecioCompra = 10.50m
        }, admin.Id);

        var porNombre = await service.ListAsync(new StockItemFilterQuery { Q = "  almacen central  " });
        Assert.Contains(porNombre, x => x.Id == conHabitual.Id);
        Assert.Contains(porNombre, x => x.Id == historico.Id);
        Assert.DoesNotContain(porNombre, x => x.Nombre == "Sal con otro");

        var historicoDto = Assert.Single(porNombre, x => x.Id == historico.Id);
        Assert.Equal(proveedorBase.Id, historicoDto.ProveedorId);
        Assert.Equal(almacen.Id, historicoDto.UltimoProveedorEntradaId);
        Assert.Equal("Almacen Central", historicoDto.UltimoProveedorEntradaNombre);

        var porUnidadEnQ = await service.ListAsync(new StockItemFilterQuery { Q = "Kg" });
        Assert.DoesNotContain(porUnidadEnQ, x => x.Id == conHabitual.Id);
        Assert.DoesNotContain(porUnidadEnQ, x => x.Id == historico.Id);

        var porProveedor = await service.ListAsync(new StockItemFilterQuery { ProveedorId = almacen.Id });
        Assert.Contains(porProveedor, x => x.Id == conHabitual.Id);
        Assert.Contains(porProveedor, x => x.Id == historico.Id);
        Assert.DoesNotContain(porProveedor, x => x.Nombre == "Sal con otro");
        Assert.Equal(proveedorBase.Id, (await service.GetByIdAsync(historico.Id))!.ProveedorId);

        var opciones = await service.ListProveedoresFiltroAsync();
        Assert.Contains(opciones, x => x.Id == almacen.Id && x.Nombre == "Almacen Central");
        Assert.Contains(opciones, x => x.Id == otro.Id);

        var inexistente = await Assert.ThrowsAsync<AppException>(() =>
            service.ListAsync(new StockItemFilterQuery { ProveedorId = 9999 }));
        Assert.Equal(400, inexistente.StatusCode);
    }

    [Fact]
    public async Task List_Unidad_FiltraYRechazaInvalida()
    {
        var (service, _, admin, proveedorBase) = CreateSut();
        var kg = await service.CreateAsync(Item("Harina", "Kg", proveedorBase.Id, cantidadInicial: 2, stockMinimo: 1), admin.Id);
        var litros = await service.CreateAsync(Item("Aceite", "L", proveedorBase.Id, cantidadInicial: 2, stockMinimo: 1), admin.Id);

        var soloKg = await service.ListAsync(new StockItemFilterQuery { Unidad = "Kg" });
        Assert.Contains(soloKg, x => x.Id == kg.Id);
        Assert.DoesNotContain(soloKg, x => x.Id == litros.Id);

        var todas = await service.ListAsync(new StockItemFilterQuery { Unidad = "  " });
        Assert.Contains(todas, x => x.Id == kg.Id);
        Assert.Contains(todas, x => x.Id == litros.Id);

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            service.ListAsync(new StockItemFilterQuery { Unidad = "Tonelada" }));
        Assert.Equal(400, ex.StatusCode);
    }

    [Fact]
    public async Task MapItem_FallbackUltimaEntrada_EnListadoAlertasGetAltaYEdicion()
    {
        var (service, db, admin, proveedorBase) = CreateSut();
        var primero = new Proveedor { Nombre = "Primero", Activo = true };
        var segundo = new Proveedor { Nombre = "Segundo", Activo = true };
        db.Proveedores.AddRange(primero, segundo);
        await db.SaveChangesAsync();

        var creado = await service.CreateAsync(Item("Queso", "Kg", proveedorBase.Id, cantidadInicial: 5, stockMinimo: 5), admin.Id);
        Assert.Equal(proveedorBase.Id, creado.UltimoProveedorEntradaId);

        await service.UpdateAsync(creado.Id, new UpdateStockItemRequest
        {
            Nombre = "Queso",
            StockMinimo = 5,
            Activo = true,
            ProveedorId = null
        });

        await service.RegistrarMovimientoAsync(creado.Id, new RegistrarMovimientoRequest
        {
            Tipo = "Entrada",
            Cantidad = 1,
            ProveedorId = primero.Id,
            PrecioCompra = 10.50m
        }, admin.Id);
        await service.RegistrarMovimientoAsync(creado.Id, new RegistrarMovimientoRequest
        {
            Tipo = "Entrada",
            Cantidad = 1,
            ProveedorId = segundo.Id,
            PrecioCompra = 10.50m
        }, admin.Id);

        segundo.Activo = false;
        await db.SaveChangesAsync();

        var get = await service.GetByIdAsync(creado.Id);
        Assert.Null(get!.ProveedorId);
        Assert.Equal(segundo.Id, get.UltimoProveedorEntradaId);
        Assert.Equal("Segundo", get.UltimoProveedorEntradaNombre);
        Assert.False(get.UltimoProveedorEntradaActivo);

        var listado = Assert.Single(await service.ListAsync(new StockItemFilterQuery()));
        Assert.Equal(segundo.Id, listado.UltimoProveedorEntradaId);

        await service.UpdateAsync(creado.Id, new UpdateStockItemRequest
        {
            Nombre = "Queso",
            StockMinimo = 7,
            Activo = true,
            ProveedorId = null
        });
        var alerta = Assert.Single(await service.ListAlertasAsync());
        Assert.Equal(segundo.Id, alerta.UltimoProveedorEntradaId);

        var editado = await service.UpdateAsync(creado.Id, new UpdateStockItemRequest
        {
            Nombre = "Queso",
            StockMinimo = 7,
            Activo = true,
            ProveedorId = null
        });
        Assert.Null(editado.ProveedorId);
        Assert.Equal(segundo.Id, editado.UltimoProveedorEntradaId);

        var alta = await service.CreateAsync(new CreateStockItemRequest
        {
            Nombre = "Crema",
            Unidad = "L",
            CantidadInicial = 2,
            StockMinimo = 1,
            Activo = true,
            ProveedorId = primero.Id,
            PrecioCompra = 10.50m
        }, admin.Id);
        Assert.Equal(primero.Id, alta.ProveedorId);
        Assert.Equal(primero.Id, alta.UltimoProveedorEntradaId);
        Assert.Equal("Primero", alta.UltimoProveedorEntradaNombre);
        Assert.True(alta.UltimoProveedorEntradaActivo);
    }

    [Fact]
    public async Task Alta_SinPrecioOCero_400()
    {
        var (service, db, admin, proveedorBase) = CreateSut();

        var sinPrecio = await Assert.ThrowsAsync<AppException>(() => service.CreateAsync(new CreateStockItemRequest
        {
            Nombre = "Sin precio",
            Unidad = "Kg",
            CantidadInicial = 2,
            StockMinimo = 1,
            Activo = true,
            ProveedorId = proveedorBase.Id
        }, admin.Id));
        var cero = await Assert.ThrowsAsync<AppException>(() => service.CreateAsync(new CreateStockItemRequest
        {
            Nombre = "Precio cero",
            Unidad = "Kg",
            CantidadInicial = 2,
            StockMinimo = 1,
            Activo = true,
            ProveedorId = proveedorBase.Id,
            PrecioCompra = 0
        }, admin.Id));
        var tresDecimales = await Assert.ThrowsAsync<AppException>(() => service.CreateAsync(new CreateStockItemRequest
        {
            Nombre = "Tres decimales",
            Unidad = "Kg",
            CantidadInicial = 2,
            StockMinimo = 1,
            Activo = true,
            ProveedorId = proveedorBase.Id,
            PrecioCompra = 10.501m
        }, admin.Id));

        Assert.Equal(400, sinPrecio.StatusCode);
        Assert.Equal("El precio de compra es obligatorio y debe ser mayor a cero.", sinPrecio.Message);
        Assert.Equal(400, cero.StatusCode);
        Assert.Equal(400, tresDecimales.StatusCode);
        Assert.Equal("El precio de compra admite hasta 2 decimales.", tresDecimales.Message);
        Assert.Empty(await db.StockItems.ToListAsync());
    }

    [Fact]
    public async Task EntradaPosterior_PisaUltimoPrecio_SalidaNoLoCambia()
    {
        var (service, db, admin, proveedorBase) = CreateSut();
        var creado = await service.CreateAsync(Item("Harina precio", "Kg", proveedorBase.Id, cantidadInicial: 4, stockMinimo: 1), admin.Id);
        Assert.Equal(10.50m, creado.PrecioCompra);

        var entrada = await service.RegistrarMovimientoAsync(creado.Id, new RegistrarMovimientoRequest
        {
            Tipo = "Entrada",
            Cantidad = 2,
            PrecioCompra = 15.75m
        }, admin.Id);

        Assert.Equal(15.75m, entrada.PrecioCompra);
        Assert.Equal(15.75m, (await service.GetByIdAsync(creado.Id))!.PrecioCompra);
        Assert.Equal(15.75m, (await db.StockItems.SingleAsync()).PrecioCompra);

        var salida = await service.RegistrarMovimientoAsync(creado.Id, new RegistrarMovimientoRequest
        {
            Tipo = "Salida",
            Cantidad = 1
        }, admin.Id);

        Assert.Null(salida.PrecioCompra);
        Assert.Equal(15.75m, (await service.GetByIdAsync(creado.Id))!.PrecioCompra);

        var historial = await service.ListMovimientosAsync(creado.Id);
        Assert.Contains(historial, m => m.Id == entrada.Id && m.PrecioCompra == 15.75m);
        Assert.Contains(historial, m => m.Id == salida.Id && m.PrecioCompra == null);
        Assert.Contains(historial, m => m.Motivo == InventarioService.MotivoAltaInicial && m.PrecioCompra == 10.50m);
    }

    [Fact]
    public async Task EntradaSinPrecio_YSalidaConPrecio_400_SaldoYPrecioIntactos()
    {
        var (service, db, admin, proveedorBase) = CreateSut();
        var creado = await service.CreateAsync(Item("Sal precio", "Kg", proveedorBase.Id, cantidadInicial: 5, stockMinimo: 1), admin.Id);
        var antes = await db.MovimientosStock.CountAsync();

        var sinPrecio = await Assert.ThrowsAsync<AppException>(() => service.RegistrarMovimientoAsync(
            creado.Id,
            new RegistrarMovimientoRequest { Tipo = "Entrada", Cantidad = 1 },
            admin.Id));
        var salidaConPrecio = await Assert.ThrowsAsync<AppException>(() => service.RegistrarMovimientoAsync(
            creado.Id,
            new RegistrarMovimientoRequest { Tipo = "Salida", Cantidad = 1, PrecioCompra = 9.99m },
            admin.Id));

        Assert.Equal(400, sinPrecio.StatusCode);
        Assert.Equal("El precio de compra es obligatorio y debe ser mayor a cero.", sinPrecio.Message);
        Assert.Equal(400, salidaConPrecio.StatusCode);
        Assert.Equal("Una salida no lleva precio de compra.", salidaConPrecio.Message);
        Assert.Equal(antes, await db.MovimientosStock.CountAsync());
        var stored = await db.StockItems.SingleAsync();
        Assert.Equal(5m, stored.CantidadActual);
        Assert.Equal(10.50m, stored.PrecioCompra);
    }

    [Fact]
    public async Task Update_NoPisaPrecioCompra()
    {
        var (service, db, admin, proveedorBase) = CreateSut();
        var creado = await service.CreateAsync(Item("Miel precio", "Kg", proveedorBase.Id, cantidadInicial: 8, stockMinimo: 1), admin.Id);

        var actualizado = await service.UpdateAsync(creado.Id, new UpdateStockItemRequest
        {
            Nombre = "Miel precio",
            StockMinimo = 2,
            Activo = true,
            ProveedorId = creado.ProveedorId
        });

        Assert.Equal(10.50m, actualizado.PrecioCompra);
        Assert.Equal(10.50m, (await db.StockItems.SingleAsync()).PrecioCompra);
        Assert.Equal(8m, actualizado.CantidadActual);
    }

    private static CreateStockItemRequest Item(
        string nombre,
        string unidad,
        int proveedorId,
        decimal cantidadInicial = 2,
        decimal stockMinimo = 1)
        => new()
        {
            Nombre = nombre,
            Unidad = unidad,
            CantidadInicial = cantidadInicial,
            StockMinimo = stockMinimo,
            ProveedorId = proveedorId,
            Activo = true,
            PrecioCompra = 10.50m
        };

    private static Usuario UsuarioDe(int rolId, string nombre, string email, string estado) => new()
    {
        Nombre = nombre,
        Email = email,
        PasswordHash = "hash",
        RolId = rolId,
        Estado = estado
    };

    private static decimal Saldo(IEnumerable<MovimientoStock> movimientos)
        => movimientos.Where(m => m.Tipo == TipoMovimientoStock.Entrada).Sum(m => m.Cantidad)
           - movimientos.Where(m => m.Tipo == TipoMovimientoStock.Salida).Sum(m => m.Cantidad);
}
