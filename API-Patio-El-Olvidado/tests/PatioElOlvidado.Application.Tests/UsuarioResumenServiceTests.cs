using Microsoft.EntityFrameworkCore;
using PatioElOlvidado.Application.Services;
using PatioElOlvidado.Domain.Entities;
using PatioElOlvidado.Domain.Enums;
using PatioElOlvidado.Infrastructure.Persistence;
using PatioElOlvidado.Infrastructure.Repositories;

namespace PatioElOlvidado.Application.Tests;

public class UsuarioResumenServiceTests
{
    private static (
        UsuarioResumenService Service,
        AppDbContext Db,
        Rol Admin,
        Rol Empleado,
        Rol Cliente,
        Puesto Puesto) CreateSut()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        var db = new AppDbContext(options);

        var admin = new Rol { Nombre = RolesSistema.Admin, Descripcion = "Admin" };
        var empleado = new Rol { Nombre = RolesSistema.Empleado, Descripcion = "Empleado" };
        var cliente = new Rol { Nombre = RolesSistema.Cliente, Descripcion = "Cliente" };
        db.Roles.AddRange(admin, empleado, cliente);
        var puesto = new Puesto { Nombre = "Mozo" };
        db.Puestos.Add(puesto);
        db.SaveChanges();

        var service = new UsuarioResumenService(new UsuarioResumenRepository(db));
        return (service, db, admin, empleado, cliente, puesto);
    }

    private static Usuario AddUsuario(AppDbContext db, Rol rol, string nombre, string email, string estado = "Activo")
    {
        var usuario = new Usuario
        {
            Nombre = nombre,
            Email = email,
            PasswordHash = "hash",
            RolId = rol.Id,
            Rol = rol,
            Estado = estado
        };
        db.Usuarios.Add(usuario);
        db.SaveChanges();
        return usuario;
    }

    private static Pedido AddPedido(
        AppDbContext db,
        int creadoPorUsuarioId,
        decimal total,
        string estado = PedidoEstado.Entregado,
        int? clienteId = null,
        DateTime? fecha = null)
    {
        var pedido = new Pedido
        {
            Tipo = PedidoTipo.Local,
            Estado = estado,
            Subtotal = total,
            Total = total,
            ClienteId = clienteId,
            CreadoPorUsuarioId = creadoPorUsuarioId,
            FechaCreacion = fecha ?? DateTime.UtcNow
        };
        db.Pedidos.Add(pedido);
        db.SaveChanges();
        return pedido;
    }

    [Fact]
    public async Task ClienteConPedidosPropios_TotalCoincide_RecientesMax5()
    {
        var (service, db, _, _, rolCliente, _) = CreateSut();
        var cuenta = AddUsuario(db, rolCliente, "Ana Cliente", "ana@test.local");
        var ficha = new Cliente
        {
            Nombre = "Ana Cliente",
            Telefono = "111",
            Email = "ana@test.local",
            Visitas = 2,
            UsuarioId = cuenta.Id,
            Activo = true
        };
        db.Clientes.Add(ficha);
        db.SaveChanges();

        var t0 = new DateTime(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);
        for (var i = 0; i < 6; i++)
            AddPedido(db, cuenta.Id, 1000m + i, clienteId: ficha.Id, fecha: t0.AddHours(i));

        var resumen = await service.GetByUsuarioIdAsync(cuenta.Id);

        Assert.NotNull(resumen);
        Assert.Equal(6, resumen.Pedidos.Total);
        Assert.Equal(5, resumen.Pedidos.Recientes.Count);
        Assert.Equal(t0.AddHours(5), resumen.Pedidos.Recientes[0].FechaCreacion);
        Assert.NotNull(resumen.Cliente);
        Assert.Equal(ficha.Id, resumen.Cliente.ClienteId);
        Assert.Equal(2, resumen.Cliente.Visitas);
        Assert.Empty(resumen.Fichajes.Recientes);
        Assert.Equal(0, resumen.Reservas.Total);
        Assert.Equal(0, resumen.MovimientosStock.Total);
    }

    [Fact]
    public async Task PedidoStaffConClienteIdDelCliente_NoSumaEnCuentaCliente()
    {
        var (service, db, _, rolEmpleado, rolCliente, puesto) = CreateSut();
        var cuentaCliente = AddUsuario(db, rolCliente, "Luis Cliente", "luis@test.local");
        var staff = AddUsuario(db, rolEmpleado, "Mozo Staff", "mozo@test.local");
        db.Empleados.Add(new Empleado
        {
            Nombre = "Mozo Staff",
            PuestoId = puesto.Id,
            TarifaHora = 2500m,
            UsuarioId = staff.Id,
            Activo = true
        });
        var ficha = new Cliente
        {
            Nombre = "Luis Cliente",
            Telefono = "222",
            UsuarioId = cuentaCliente.Id,
            Activo = true
        };
        db.Clientes.Add(ficha);
        db.SaveChanges();

        AddPedido(db, staff.Id, 3500m, clienteId: ficha.Id);
        AddPedido(db, cuentaCliente.Id, 1200m, clienteId: ficha.Id);

        var resumenCliente = await service.GetByUsuarioIdAsync(cuentaCliente.Id);
        var resumenStaff = await service.GetByUsuarioIdAsync(staff.Id);

        Assert.NotNull(resumenCliente);
        Assert.Equal(1, resumenCliente.Pedidos.Total);
        Assert.Equal(1200m, resumenCliente.Pedidos.SumaTotalPedidos);
        Assert.NotNull(resumenStaff);
        Assert.Equal(1, resumenStaff.Pedidos.Total);
        Assert.Equal(3500m, resumenStaff.Pedidos.SumaTotalPedidos);
    }

    [Fact]
    public async Task EmpleadoConFicha_BloqueEmpleadoConPuesto_YFichajes()
    {
        var (service, db, _, rolEmpleado, _, puesto) = CreateSut();
        var cuenta = AddUsuario(db, rolEmpleado, "Mora Moza", "mora@test.local");
        var ficha = new Empleado
        {
            Nombre = "Mora Moza",
            PuestoId = puesto.Id,
            TarifaHora = 2500m,
            HorasTrabajadas = 8.5m,
            UsuarioId = cuenta.Id,
            Activo = true
        };
        db.Empleados.Add(ficha);
        db.SaveChanges();

        var entrada = new DateTime(2026, 12, 10, 12, 0, 0, DateTimeKind.Utc);
        db.Fichajes.Add(new Fichaje
        {
            EmpleadoId = ficha.Id,
            EntradaUtc = entrada,
            SalidaUtc = entrada.AddHours(4),
            Horas = 4m,
            Tipo = FichajeTipo.Reloj
        });
        db.Fichajes.Add(new Fichaje
        {
            EmpleadoId = ficha.Id,
            EntradaUtc = entrada.AddDays(1),
            SalidaUtc = null,
            Horas = null,
            Tipo = FichajeTipo.Reloj
        });
        db.SaveChanges();

        var resumen = await service.GetByUsuarioIdAsync(cuenta.Id);

        Assert.NotNull(resumen);
        Assert.NotNull(resumen.Empleado);
        Assert.Equal(ficha.Id, resumen.Empleado.EmpleadoId);
        Assert.Equal("Mozo", resumen.Empleado.PuestoNombre);
        Assert.Equal(8.5m, resumen.Empleado.HorasTrabajadas);
        Assert.Equal(2500m, resumen.Empleado.TarifaHora);
        Assert.True(resumen.Empleado.TieneFichajeAbierto);
        Assert.Equal(2, resumen.Fichajes.Total);
        Assert.Equal(1, resumen.Fichajes.Cerrados);
        Assert.Equal(1, resumen.Fichajes.Abiertos);
        Assert.Equal(4m, resumen.Fichajes.HorasCerradas);
        Assert.Equal(2, resumen.Fichajes.Recientes.Count);
        Assert.Null(resumen.Cliente);
    }

    [Fact]
    public async Task AdminConMovimientosYLiquidacionesGeneradas()
    {
        var (service, db, rolAdmin, rolEmpleado, _, puesto) = CreateSut();
        var admin = AddUsuario(db, rolAdmin, "Admin Patio", "admin@test.local");
        var empUser = AddUsuario(db, rolEmpleado, "Cocinero", "cocinero@test.local");
        var ficha = new Empleado
        {
            Nombre = "Cocinero",
            PuestoId = puesto.Id,
            TarifaHora = 3000m,
            UsuarioId = empUser.Id,
            Activo = true
        };
        db.Empleados.Add(ficha);
        var item = new StockItem
        {
            Nombre = "Harina",
            Unidad = UnidadStock.Kg,
            CantidadActual = 10,
            StockMinimo = 2,
            Activo = true,
            Version = new byte[] { 1 }
        };
        db.StockItems.Add(item);
        db.SaveChanges();

        db.MovimientosStock.Add(new MovimientoStock
        {
            StockItemId = item.Id,
            Tipo = TipoMovimientoStock.Entrada,
            Cantidad = 5,
            FechaUtc = new DateTime(2026, 12, 11, 10, 0, 0, DateTimeKind.Utc),
            RegistradoPorUsuarioId = admin.Id
        });
        db.MovimientosStock.Add(new MovimientoStock
        {
            StockItemId = item.Id,
            Tipo = TipoMovimientoStock.Salida,
            Cantidad = 1,
            FechaUtc = new DateTime(2026, 12, 12, 10, 0, 0, DateTimeKind.Utc),
            RegistradoPorUsuarioId = admin.Id
        });
        db.Liquidaciones.Add(new Liquidacion
        {
            EmpleadoId = ficha.Id,
            PeriodoDesde = new DateOnly(2026, 12, 1),
            PeriodoHasta = new DateOnly(2026, 12, 15),
            Horas = 10,
            TarifaHoraSnapshot = 3000m,
            Monto = 30000m,
            GeneradaEnUtc = new DateTime(2026, 12, 16, 9, 0, 0, DateTimeKind.Utc),
            GeneradaPorUsuarioId = admin.Id
        });
        db.HistoriaRestaurante.Add(new HistoriaRestaurante
        {
            Id = 1,
            Titulo = "Patio El Olvidado",
            Texto = "Texto",
            ActualizadoUtc = new DateTime(2026, 12, 18, 8, 0, 0, DateTimeKind.Utc),
            ActualizadoPorUsuarioId = admin.Id
        });
        db.SaveChanges();

        var resumen = await service.GetByUsuarioIdAsync(admin.Id);

        Assert.NotNull(resumen);
        Assert.Equal(2, resumen.MovimientosStock.Total);
        Assert.Equal(1, resumen.MovimientosStock.Entradas);
        Assert.Equal(1, resumen.MovimientosStock.Salidas);
        Assert.Equal("Harina", resumen.MovimientosStock.Recientes[0].StockItemNombre);
        Assert.Equal(1, resumen.LiquidacionesGeneradas.Total);
        Assert.Equal(30000m, resumen.LiquidacionesGeneradas.MontoTotal);
        Assert.Equal("Cocinero", resumen.LiquidacionesGeneradas.Recientes[0].EmpleadoNombre);
        Assert.True(resumen.Historia.EsUltimoEditor);
        Assert.Equal(0, resumen.LiquidacionesRecibidas.Total);
        Assert.Null(resumen.Empleado);
    }

    [Fact]
    public async Task UsuarioSinActividad_TotalesCero_ListasVacias()
    {
        var (service, db, rolAdmin, _, _, _) = CreateSut();
        var cuenta = AddUsuario(db, rolAdmin, "Sin Actividad", "vacio@test.local");

        var resumen = await service.GetByUsuarioIdAsync(cuenta.Id);

        Assert.NotNull(resumen);
        Assert.Equal(cuenta.Id, resumen.UsuarioId);
        Assert.Null(resumen.Cliente);
        Assert.Null(resumen.Empleado);
        Assert.Equal(0, resumen.Pedidos.Total);
        Assert.Equal(0m, resumen.Pedidos.SumaTotalPedidos);
        Assert.Empty(resumen.Pedidos.Recientes);
        Assert.Equal(0, resumen.Reservas.Total);
        Assert.Empty(resumen.Reservas.Recientes);
        Assert.Equal(0, resumen.Fichajes.Total);
        Assert.Empty(resumen.Fichajes.Recientes);
        Assert.Equal(0, resumen.LiquidacionesRecibidas.Total);
        Assert.Empty(resumen.LiquidacionesRecibidas.Recientes);
        Assert.Equal(0, resumen.MovimientosStock.Total);
        Assert.Empty(resumen.MovimientosStock.Recientes);
        Assert.Equal(0, resumen.LiquidacionesGeneradas.Total);
        Assert.Empty(resumen.LiquidacionesGeneradas.Recientes);
        Assert.False(resumen.Historia.EsUltimoEditor);
        Assert.Null(resumen.Historia.ActualizadoUtc);
    }

    [Fact]
    public async Task IdInexistente_DevuelveNull()
    {
        var (service, _, _, _, _, _) = CreateSut();

        var resumen = await service.GetByUsuarioIdAsync(9999);

        Assert.Null(resumen);
    }

    [Fact]
    public async Task SumaTotalPedidos_EsSumaDePedidoTotalCreadosPorLaCuenta()
    {
        var (service, db, _, _, rolCliente, _) = CreateSut();
        var cuenta = AddUsuario(db, rolCliente, "Suma Cliente", "suma@test.local");
        AddPedido(db, cuenta.Id, 1500.50m, PedidoEstado.Entregado);
        AddPedido(db, cuenta.Id, 2000m, PedidoEstado.Cancelado);
        AddPedido(db, cuenta.Id, 800.25m, PedidoEstado.EnPreparacion);

        var resumen = await service.GetByUsuarioIdAsync(cuenta.Id);

        Assert.NotNull(resumen);
        Assert.Equal(3, resumen.Pedidos.Total);
        Assert.Equal(1, resumen.Pedidos.Entregado);
        Assert.Equal(1, resumen.Pedidos.Cancelado);
        Assert.Equal(1, resumen.Pedidos.EnPreparacion);
        Assert.Equal(0, resumen.Pedidos.Cobrado);
        Assert.Equal(4300.75m, resumen.Pedidos.SumaTotalPedidos);
    }

    [Fact]
    public async Task Pedidos_BucketCobrado_SumaEstadosIgualTotal()
    {
        var (service, db, _, _, rolCliente, _) = CreateSut();
        var cuenta = AddUsuario(db, rolCliente, "Cobrado Cliente", "cobrado@test.local");
        AddPedido(db, cuenta.Id, 1000m, PedidoEstado.EnPreparacion);
        AddPedido(db, cuenta.Id, 1100m, PedidoEstado.Listo);
        AddPedido(db, cuenta.Id, 1200m, PedidoEstado.Entregado);
        AddPedido(db, cuenta.Id, 1300m, PedidoEstado.Cobrado);
        AddPedido(db, cuenta.Id, 1400m, PedidoEstado.Cancelado);

        var resumen = await service.GetByUsuarioIdAsync(cuenta.Id);

        Assert.NotNull(resumen);
        Assert.Equal(5, resumen.Pedidos.Total);
        Assert.Equal(1, resumen.Pedidos.EnPreparacion);
        Assert.Equal(1, resumen.Pedidos.Listo);
        Assert.Equal(1, resumen.Pedidos.Entregado);
        Assert.Equal(1, resumen.Pedidos.Cobrado);
        Assert.Equal(1, resumen.Pedidos.Cancelado);
        Assert.Equal(
            resumen.Pedidos.Total,
            resumen.Pedidos.EnPreparacion
                + resumen.Pedidos.Listo
                + resumen.Pedidos.Entregado
                + resumen.Pedidos.Cobrado
                + resumen.Pedidos.Cancelado);
        Assert.Contains(resumen.Pedidos.Recientes, p => p.Estado == PedidoEstado.Cobrado);
    }

    [Fact]
    public async Task TrasCambioDeRol_BloqueEmpleadoSigue_D3ClienteSeMantiene()
    {
        var (service, db, rolAdmin, rolEmpleado, rolCliente, puesto) = CreateSut();
        var cuentaCliente = AddUsuario(db, rolCliente, "Ficha Off", "fichaoff@test.local");
        var fichaCliente = new Cliente
        {
            Nombre = "Ficha Off",
            Telefono = "333",
            Visitas = 4,
            UsuarioId = cuentaCliente.Id,
            Activo = true
        };
        db.Clientes.Add(fichaCliente);
        db.SaveChanges();
        AddPedido(db, cuentaCliente.Id, 900m, clienteId: fichaCliente.Id);

        fichaCliente.UsuarioId = null;
        fichaCliente.Activo = false;
        cuentaCliente.RolId = rolAdmin.Id;
        cuentaCliente.Rol = rolAdmin;
        db.SaveChanges();

        var resumenCliente = await service.GetByUsuarioIdAsync(cuentaCliente.Id);
        Assert.NotNull(resumenCliente);
        Assert.Null(resumenCliente.Cliente);
        Assert.Equal(1, resumenCliente.Pedidos.Total);
        Assert.Equal(900m, resumenCliente.Pedidos.SumaTotalPedidos);

        var cuentaEmp = AddUsuario(db, rolEmpleado, "Emp Keep", "empkeep@test.local");
        var fichaEmp = new Empleado
        {
            Nombre = "Emp Keep",
            PuestoId = puesto.Id,
            TarifaHora = 2500m,
            HorasTrabajadas = 3m,
            UsuarioId = cuentaEmp.Id,
            Activo = true
        };
        db.Empleados.Add(fichaEmp);
        db.SaveChanges();
        db.Fichajes.Add(new Fichaje
        {
            EmpleadoId = fichaEmp.Id,
            EntradaUtc = DateTime.UtcNow.AddHours(-2),
            SalidaUtc = DateTime.UtcNow,
            Horas = 2m,
            Tipo = FichajeTipo.Reloj
        });
        AddPedido(db, cuentaEmp.Id, 500m);
        db.SaveChanges();

        cuentaEmp.RolId = rolAdmin.Id;
        cuentaEmp.Rol = rolAdmin;
        db.SaveChanges();

        var resumenEmp = await service.GetByUsuarioIdAsync(cuentaEmp.Id);
        Assert.NotNull(resumenEmp);
        Assert.NotNull(resumenEmp.Empleado);
        Assert.Equal(fichaEmp.Id, resumenEmp.Empleado.EmpleadoId);
        Assert.Equal("Mozo", resumenEmp.Empleado.PuestoNombre);
        Assert.Equal(3m, resumenEmp.Empleado.HorasTrabajadas);
        Assert.Equal(1, resumenEmp.Fichajes.Total);
        Assert.Equal(1, resumenEmp.Pedidos.Total);
        Assert.Equal(RolesSistema.Admin, resumenEmp.RolNombre);
    }
}
