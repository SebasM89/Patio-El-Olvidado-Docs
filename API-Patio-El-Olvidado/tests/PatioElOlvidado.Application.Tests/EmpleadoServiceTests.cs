using Microsoft.EntityFrameworkCore;
using PatioElOlvidado.Application.Common;
using PatioElOlvidado.Application.DTOs.Empleados;
using PatioElOlvidado.Application.Interfaces;
using PatioElOlvidado.Application.Services;
using PatioElOlvidado.Domain.Entities;
using PatioElOlvidado.Domain.Enums;
using PatioElOlvidado.Infrastructure.Persistence;
using PatioElOlvidado.Infrastructure.Repositories;

namespace PatioElOlvidado.Application.Tests;

public class EmpleadoServiceTests
{
    private static (EmpleadoService Service, AppDbContext Db, Usuario UsuarioEmpleado, Puesto PuestoMozo) CreateSut()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        var db = new AppDbContext(options);

        var rolEmpleado = new Rol { Nombre = RolesSistema.Empleado, Descripcion = "Empleado" };
        var rolAdmin = new Rol { Nombre = RolesSistema.Admin, Descripcion = "Admin" };
        var rolCliente = new Rol { Nombre = RolesSistema.Cliente, Descripcion = "Cliente" };
        db.Roles.AddRange(rolEmpleado, rolAdmin, rolCliente);

        var puestoMozo = new Puesto { Nombre = "Mozo" };
        var puestoCocinero = new Puesto { Nombre = "Cocinero" };
        db.Puestos.AddRange(puestoMozo, puestoCocinero);
        db.SaveChanges();

        var usuarioEmpleado = new Usuario
        {
            Nombre = "User Empleado",
            Email = "e@test.local",
            PasswordHash = "x",
            RolId = rolEmpleado.Id,
            Estado = UsuarioEstado.Activo,
            Rol = rolEmpleado
        };
        var usuarioAdmin = new Usuario
        {
            Nombre = "User Admin",
            Email = "a@test.local",
            PasswordHash = "x",
            RolId = rolAdmin.Id,
            Estado = UsuarioEstado.Activo,
            Rol = rolAdmin
        };
        db.Usuarios.AddRange(usuarioEmpleado, usuarioAdmin);
        db.SaveChanges();

        var service = new EmpleadoService(
            new EmpleadoRepository(db),
            new FichajeRepository(db),
            new LiquidacionRepository(db),
            new UsuarioRepository(db),
            new PuestoRepository(db),
            new UnitOfWork(db));

        return (service, db, usuarioEmpleado, puestoMozo);
    }

    private static async Task<Empleado> SeedFichaAsync(
        AppDbContext db,
        string nombre,
        decimal tarifa,
        int? usuarioId = null,
        int? puestoId = null,
        decimal horas = 0m)
    {
        var empleado = new Empleado
        {
            Nombre = nombre,
            TarifaHora = tarifa,
            UsuarioId = usuarioId,
            PuestoId = puestoId,
            HorasTrabajadas = horas,
            Activo = true
        };
        db.Empleados.Add(empleado);
        await db.SaveChangesAsync();
        return empleado;
    }

    [Fact]
    public async Task List_Ok_ExponePuestoIdYNombre()
    {
        var (service, db, _, puesto) = CreateSut();
        var created = await SeedFichaAsync(db, "Ana", 2000m, puestoId: puesto.Id);

        var list = await service.ListAsync(new EmpleadoFilterQuery { Activo = true });
        var dto = Assert.Single(list, e => e.Id == created.Id);
        Assert.Equal(0m, dto.HorasTrabajadas);
        Assert.Equal(puesto.Id, dto.PuestoId);
        Assert.Equal("Mozo", dto.Puesto);
    }

    [Fact]
    public async Task List_FiltroQ_BuscaEnPuestosNombre()
    {
        var (service, db, _, puesto) = CreateSut();
        await SeedFichaAsync(db, "Ana", 2000m, puestoId: puesto.Id);
        await SeedFichaAsync(db, "Luis", 2000m);

        var list = await service.ListAsync(new EmpleadoFilterQuery { Q = "Mozo" });
        Assert.Single(list);
        Assert.Equal("Ana", list[0].Nombre);
    }

    [Fact]
    public async Task GetById_EmpleadoRol_SoloPropio_RN07()
    {
        var (service, db, usuario, puesto) = CreateSut();
        var propio = await SeedFichaAsync(db, "Propio", 1500m, usuario.Id, puesto.Id);
        var ajeno = await SeedFichaAsync(db, "Ajeno", 1500m, puestoId: puesto.Id);

        Assert.NotNull(await service.GetByIdAsync(propio.Id, usuario.Id, RolesSistema.Empleado));
        Assert.Null(await service.GetByIdAsync(ajeno.Id, usuario.Id, RolesSistema.Empleado));
        Assert.NotNull(await service.GetByIdAsync(ajeno.Id, 1, RolesSistema.Admin));
    }

    [Fact]
    public async Task Fichaje_SegundaEntrada_Throws409()
    {
        var (service, db, usuario, puesto) = CreateSut();
        var emp = await SeedFichaAsync(db, "Ficha", 1000m, usuario.Id, puesto.Id);

        await service.RegistrarEntradaMeAsync(usuario.Id);

        var ex = await Assert.ThrowsAsync<AppException>(
            () => service.RegistrarEntradaMeAsync(usuario.Id));
        Assert.Equal(409, ex.StatusCode);
        Assert.Contains("abierto", ex.Message, StringComparison.OrdinalIgnoreCase);
        _ = emp;
    }

    [Fact]
    public async Task Fichaje_SalidaSinAbierto_Throws409()
    {
        var (service, db, usuario, puesto) = CreateSut();
        await SeedFichaAsync(db, "SinAbierto", 1000m, usuario.Id, puesto.Id);

        var ex = await Assert.ThrowsAsync<AppException>(
            () => service.RegistrarSalidaMeAsync(usuario.Id));
        Assert.Equal(409, ex.StatusCode);
    }

    [Fact]
    public async Task Fichaje_Cierre_IncrementaHorasTrabajadas()
    {
        var (service, db, usuario, puesto) = CreateSut();
        var emp = await SeedFichaAsync(db, "Cierre", 1000m, usuario.Id, puesto.Id);

        await service.RegistrarEntradaMeAsync(usuario.Id);
        var abierto = await db.Fichajes.FirstAsync(f => f.EmpleadoId == emp.Id);
        abierto.EntradaUtc = DateTime.UtcNow.AddHours(-2);
        await db.SaveChangesAsync();

        var cerrado = await service.RegistrarSalidaMeAsync(usuario.Id);
        Assert.NotNull(cerrado.SalidaUtc);
        Assert.True(cerrado.Horas > 0);
        Assert.Equal("Reloj", cerrado.Tipo);

        var me = await service.GetMeAsync(usuario.Id);
        Assert.NotNull(me);
        Assert.Equal(cerrado.Horas, me!.HorasTrabajadas);
    }

    [Fact]
    public async Task Liquidacion_PreviewYGenerar_Ok()
    {
        var (service, db, usuario, puesto) = CreateSut();
        var admin = await db.Usuarios.FirstAsync(u => u.Email == "a@test.local");
        var emp = await SeedFichaAsync(db, "Liq", 2000m, usuario.Id, puesto.Id);

        await service.RegistrarEntradaMeAsync(usuario.Id);
        var abierto = await db.Fichajes.FirstAsync(f => f.EmpleadoId == emp.Id);
        abierto.EntradaUtc = DateTime.UtcNow.AddHours(-1);
        await db.SaveChangesAsync();
        await service.RegistrarSalidaMeAsync(usuario.Id);

        var hoy = DateOnly.FromDateTime(DateTime.UtcNow);
        var preview = await service.PreviewLiquidacionAsync(emp.Id, hoy, hoy);
        Assert.True(preview.Horas > 0);
        Assert.Equal(FichajeRulesExpected(preview.Horas, 2000m), preview.Monto);

        var generada = await service.GenerarLiquidacionAsync(
            emp.Id,
            new CreateLiquidacionRequest { PeriodoDesde = hoy, PeriodoHasta = hoy },
            admin.Id);

        Assert.Equal(preview.Horas, generada.Horas);
        Assert.Equal(2000m, generada.TarifaHoraSnapshot);
        Assert.Equal(preview.Monto, generada.Monto);

        var historial = await service.ListMeLiquidacionesAsync(usuario.Id);
        Assert.Contains(historial, l => l.Id == generada.Id);
    }

    [Fact]
    public async Task Update_AsignarUsuarioNoEmpleadoActivo_Ok()
    {
        var (service, db, _, puesto) = CreateSut();
        var ficha = await SeedFichaAsync(db, "LinkCli", 1000m, puestoId: puesto.Id);
        var clienteRol = await db.Roles.FirstAsync(r => r.Nombre == RolesSistema.Cliente);
        var usuarioCliente = new Usuario
        {
            Nombre = "Cli",
            Email = "cli@test.local",
            PasswordHash = "x",
            RolId = clienteRol.Id,
            Estado = UsuarioEstado.Activo,
            Rol = clienteRol
        };
        db.Usuarios.Add(usuarioCliente);
        await db.SaveChangesAsync();

        var updated = await service.UpdateAsync(ficha.Id, new UpdateEmpleadoRequest
        {
            Nombre = "LinkCli",
            TarifaHora = 1000m,
            PuestoId = puesto.Id,
            UsuarioId = usuarioCliente.Id,
            Activo = true
        });
        Assert.Equal(usuarioCliente.Id, updated.UsuarioId);
        Assert.Equal("Cli", updated.Nombre);
    }

    [Fact]
    public async Task Update_ReenviarVinculoCuentaNoEmpleado_Ok()
    {
        var (service, db, _, puesto) = CreateSut();
        var admin = await db.Usuarios.FirstAsync(u => u.Email == "a@test.local");
        var ficha = await SeedFichaAsync(db, "KeepAdmin", 1000m, admin.Id, puesto.Id);

        var updated = await service.UpdateAsync(ficha.Id, new UpdateEmpleadoRequest
        {
            Nombre = "KeepAdmin Edit",
            TarifaHora = 1100m,
            PuestoId = puesto.Id,
            UsuarioId = admin.Id,
            Activo = true
        });

        Assert.Equal(admin.Id, updated.UsuarioId);
        Assert.Equal("User Admin", updated.Nombre);
        Assert.Equal(1100m, updated.TarifaHora);
    }

    [Fact]
    public async Task Update_FichaLigada_OtroNombre_PersisteElDeLaCuenta()
    {
        var (service, db, usuario, puesto) = CreateSut();
        var ficha = await SeedFichaAsync(db, "Nombre Ficha", 1000m, usuario.Id, puesto.Id);

        var updated = await service.UpdateAsync(ficha.Id, new UpdateEmpleadoRequest
        {
            Nombre = "Otro Nombre",
            TarifaHora = 1000m,
            PuestoId = puesto.Id,
            UsuarioId = usuario.Id,
            Activo = true
        });

        Assert.Equal(usuario.Id, updated.UsuarioId);
        Assert.Equal("User Empleado", updated.Nombre);
        var stored = await db.Empleados.FirstAsync(e => e.Id == ficha.Id);
        Assert.Equal("User Empleado", stored.Nombre);
    }

    [Fact]
    public async Task Update_ReenviarVinculoCuentaInactiva_Ok()
    {
        var (service, db, usuario, puesto) = CreateSut();
        usuario.Estado = UsuarioEstado.Inactivo;
        await db.SaveChangesAsync();
        var ficha = await SeedFichaAsync(db, "KeepInactivo", 1000m, usuario.Id, puesto.Id);

        var updated = await service.UpdateAsync(ficha.Id, new UpdateEmpleadoRequest
        {
            Nombre = "KeepInactivo",
            TarifaHora = 1000m,
            PuestoId = puesto.Id,
            UsuarioId = usuario.Id,
            Activo = true
        });

        Assert.Equal(usuario.Id, updated.UsuarioId);
    }

    [Fact]
    public async Task Update_DesvincularFichaYaLigada_Throws400()
    {
        var (service, db, usuario, puesto) = CreateSut();
        var ficha = await SeedFichaAsync(db, "NoUnlink", 1000m, usuario.Id, puesto.Id);

        var ex = await Assert.ThrowsAsync<AppException>(() => service.UpdateAsync(ficha.Id, new UpdateEmpleadoRequest
        {
            Nombre = "NoUnlink",
            TarifaHora = 1000m,
            PuestoId = puesto.Id,
            UsuarioId = null,
            Activo = true
        }));

        Assert.Equal(400, ex.StatusCode);
        var stored = await db.Empleados.FirstAsync(e => e.Id == ficha.Id);
        Assert.Equal(usuario.Id, stored.UsuarioId);
    }

    [Fact]
    public async Task Update_FichaSinCuenta_UsuarioIdNull_Ok()
    {
        var (service, db, _, puesto) = CreateSut();
        var ficha = await SeedFichaAsync(db, "SinCuenta", 1000m, puestoId: puesto.Id);

        var updated = await service.UpdateAsync(ficha.Id, new UpdateEmpleadoRequest
        {
            Nombre = "SinCuenta Edit",
            TarifaHora = 1200m,
            PuestoId = puesto.Id,
            UsuarioId = null,
            Activo = true
        });

        Assert.Null(updated.UsuarioId);
        Assert.Equal("SinCuenta Edit", updated.Nombre);
    }

    [Fact]
    public async Task Update_PuestoId_SelectCatalogo()
    {
        var (service, db, _, puesto) = CreateSut();
        var cocinero = await db.Puestos.FirstAsync(p => p.Nombre == "Cocinero");
        var ficha = await SeedFichaAsync(db, "Cambio", 1000m, puestoId: puesto.Id);

        var updated = await service.UpdateAsync(ficha.Id, new UpdateEmpleadoRequest
        {
            Nombre = "Cambio",
            PuestoId = cocinero.Id,
            TarifaHora = 1000m,
            Activo = true
        });

        Assert.Equal(cocinero.Id, updated.PuestoId);
        Assert.Equal("Cocinero", updated.Puesto);
    }

    [Fact]
    public async Task Update_PuestoInexistente_Throws400()
    {
        var (service, db, _, puesto) = CreateSut();
        var ficha = await SeedFichaAsync(db, "BadPuesto", 1000m, puestoId: puesto.Id);

        var ex = await Assert.ThrowsAsync<AppException>(() => service.UpdateAsync(ficha.Id, new UpdateEmpleadoRequest
        {
            Nombre = "BadPuesto",
            PuestoId = 9999,
            TarifaHora = 1000m,
            Activo = true
        }));
        Assert.Equal(400, ex.StatusCode);
    }

    [Fact]
    public async Task Update_PuestoNull_SoloSiLegadoSinPuesto()
    {
        var (service, db, _, puesto) = CreateSut();
        var legado = await SeedFichaAsync(db, "Legado", 1000m);
        var conPuesto = await SeedFichaAsync(db, "ConPuesto", 1000m, puestoId: puesto.Id);

        var ok = await service.UpdateAsync(legado.Id, new UpdateEmpleadoRequest
        {
            Nombre = "Legado",
            PuestoId = null,
            TarifaHora = 1100m,
            Activo = true
        });
        Assert.Null(ok.PuestoId);

        var ex = await Assert.ThrowsAsync<AppException>(() => service.UpdateAsync(conPuesto.Id, new UpdateEmpleadoRequest
        {
            Nombre = "ConPuesto",
            PuestoId = null,
            TarifaHora = 1000m,
            Activo = true
        }));
        Assert.Equal(400, ex.StatusCode);
    }

    [Fact]
    public async Task Servicio_NoExponeCreateAsync()
    {
        Assert.Null(typeof(EmpleadoService).GetMethod("CreateAsync"));
        Assert.Null(typeof(IEmpleadoService).GetMethod("CreateAsync"));
    }

    [Fact]
    public async Task Delete_SoftDelete_ActivoFalse()
    {
        var (service, db, _, puesto) = CreateSut();
        var created = await SeedFichaAsync(db, "Baja", 1000m, puestoId: puesto.Id);

        await service.DeleteAsync(created.Id);
        var entity = await db.Empleados.FirstAsync(e => e.Id == created.Id);
        Assert.False(entity.Activo);
    }

    [Fact]
    public async Task CargaManual_OchoHoras_SumaHorasTrabajadasYPreview()
    {
        var (service, db, usuario, puesto) = CreateSut();
        var emp = await SeedFichaAsync(db, "Manual8", 2000m, usuario.Id, puesto.Id);
        var hoy = DateOnly.FromDateTime(DateTime.UtcNow);

        var dto = await service.CargarHorasManualAsync(emp.Id, new CargarHorasManualRequest
        {
            Fecha = hoy,
            Horas = 8m
        });

        Assert.Equal("Manual", dto.Tipo);
        Assert.Equal(8m, dto.Horas);
        Assert.Equal(hoy.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc), dto.EntradaUtc);
        Assert.Equal(dto.EntradaUtc.AddHours(8), dto.SalidaUtc);
        Assert.False(dto.Abierto);

        var ficha = await db.Empleados.FirstAsync(e => e.Id == emp.Id);
        Assert.Equal(8m, ficha.HorasTrabajadas);

        var preview = await service.PreviewLiquidacionAsync(emp.Id, hoy, hoy);
        Assert.Equal(8m, preview.Horas);
        Assert.Equal(FichajeRulesExpected(8m, 2000m), preview.Monto);

        var listado = await service.ListFichajesAsync(emp.Id);
        Assert.Contains(listado, f => f.Id == dto.Id && f.Tipo == "Manual");
    }

    [Fact]
    public async Task CargaManual_CeroNegativaFutura_Throws400()
    {
        var (service, db, _, puesto) = CreateSut();
        var emp = await SeedFichaAsync(db, "ManualBad", 1000m, puestoId: puesto.Id);
        var hoy = DateOnly.FromDateTime(DateTime.UtcNow);

        var cero = await Assert.ThrowsAsync<AppException>(() =>
            service.CargarHorasManualAsync(emp.Id, new CargarHorasManualRequest { Fecha = hoy, Horas = 0m }));
        Assert.Equal(400, cero.StatusCode);

        var negativa = await Assert.ThrowsAsync<AppException>(() =>
            service.CargarHorasManualAsync(emp.Id, new CargarHorasManualRequest { Fecha = hoy, Horas = -1m }));
        Assert.Equal(400, negativa.StatusCode);

        var futura = await Assert.ThrowsAsync<AppException>(() =>
            service.CargarHorasManualAsync(emp.Id, new CargarHorasManualRequest
            {
                Fecha = hoy.AddDays(1),
                Horas = 4m
            }));
        Assert.Equal(400, futura.StatusCode);
    }

    [Fact]
    public async Task CargaManual_FichajeAbierto_Throws409()
    {
        var (service, db, usuario, puesto) = CreateSut();
        var emp = await SeedFichaAsync(db, "ManualAbierto", 1000m, usuario.Id, puesto.Id);
        await service.RegistrarEntradaAsync(emp.Id);

        var hoy = DateOnly.FromDateTime(DateTime.UtcNow);
        var ex = await Assert.ThrowsAsync<AppException>(() =>
            service.CargarHorasManualAsync(emp.Id, new CargarHorasManualRequest { Fecha = hoy, Horas = 4m }));
        Assert.Equal(409, ex.StatusCode);
    }

    [Fact]
    public async Task CargaManual_Tope24_Throws400_YVariasCargasMismoDiaOk()
    {
        var (service, db, _, puesto) = CreateSut();
        var emp = await SeedFichaAsync(db, "ManualTope", 1000m, puestoId: puesto.Id);
        var hoy = DateOnly.FromDateTime(DateTime.UtcNow);

        await service.CargarHorasManualAsync(emp.Id, new CargarHorasManualRequest { Fecha = hoy, Horas = 16m });
        await service.CargarHorasManualAsync(emp.Id, new CargarHorasManualRequest { Fecha = hoy, Horas = 8m });

        var ficha = await db.Empleados.FirstAsync(e => e.Id == emp.Id);
        Assert.Equal(24m, ficha.HorasTrabajadas);

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            service.CargarHorasManualAsync(emp.Id, new CargarHorasManualRequest { Fecha = hoy, Horas = 0.5m }));
        Assert.Equal(400, ex.StatusCode);
    }

    [Fact]
    public async Task CargaManual_Inactivo_Permitido_RelojSigueBloqueado()
    {
        var (service, db, _, puesto) = CreateSut();
        var emp = await SeedFichaAsync(db, "ManualInactivo", 1000m, puestoId: puesto.Id);
        emp.Activo = false;
        await db.SaveChangesAsync();

        var hoy = DateOnly.FromDateTime(DateTime.UtcNow);
        var dto = await service.CargarHorasManualAsync(emp.Id, new CargarHorasManualRequest
        {
            Fecha = hoy,
            Horas = 3.5m
        });
        Assert.Equal("Manual", dto.Tipo);
        Assert.Equal(3.5m, dto.Horas);

        var reloj = await Assert.ThrowsAsync<AppException>(() => service.RegistrarEntradaAsync(emp.Id));
        Assert.Equal(400, reloj.StatusCode);
    }

    [Fact]
    public async Task Fichaje_Reloj_SigueTipoReloj()
    {
        var (service, db, usuario, puesto) = CreateSut();
        var emp = await SeedFichaAsync(db, "RelojTipo", 1000m, usuario.Id, puesto.Id);

        var abierto = await service.RegistrarEntradaAsync(emp.Id);
        Assert.Equal("Reloj", abierto.Tipo);
        Assert.True(abierto.Abierto);

        var stored = await db.Fichajes.FirstAsync(f => f.Id == abierto.Id);
        stored.EntradaUtc = DateTime.UtcNow.AddHours(-1);
        await db.SaveChangesAsync();

        var cerrado = await service.RegistrarSalidaAsync(emp.Id);
        Assert.Equal("Reloj", cerrado.Tipo);
        Assert.False(cerrado.Abierto);
    }

    [Fact]
    public async Task CargaManual_EmpleadoInexistente_Throws404()
    {
        var (service, _, _, _) = CreateSut();
        var hoy = DateOnly.FromDateTime(DateTime.UtcNow);

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            service.CargarHorasManualAsync(9999, new CargarHorasManualRequest { Fecha = hoy, Horas = 2m }));
        Assert.Equal(404, ex.StatusCode);
    }

    private static decimal FichajeRulesExpected(decimal horas, decimal tarifa)
        => decimal.Round(horas * tarifa, 2, MidpointRounding.AwayFromZero);
}
