using Microsoft.EntityFrameworkCore;
using PatioElOlvidado.Application.Common;
using PatioElOlvidado.Application.DTOs.Reservas;
using PatioElOlvidado.Application.Services;
using PatioElOlvidado.Domain.Constants;
using PatioElOlvidado.Domain.Entities;
using PatioElOlvidado.Domain.Enums;
using PatioElOlvidado.Infrastructure.Persistence;
using PatioElOlvidado.Infrastructure.Repositories;

namespace PatioElOlvidado.Application.Tests;

public class ReservaServiceTests
{
    private static readonly DateOnly Fecha = new(2026, 9, 26);
    private static readonly TimeOnly Doce = new(12, 0);
    private static readonly TimeOnly Trece = new(13, 0);
    private static readonly TimeOnly TreceMedia = new(13, 30);
    private static readonly TimeOnly Catorce = new(14, 0);

    private sealed record Seed(
        int AdminId,
        int EmpleadoId,
        int UsuarioClienteAId,
        int UsuarioClienteBId,
        int ClienteAId,
        int ClienteBId,
        int ClienteInactivoId,
        int Ambiente1Id,
        int Ambiente2Id);

    private sealed class MutableClock : TimeProvider
    {
        public DateTimeOffset UtcNow { get; set; }
        public override DateTimeOffset GetUtcNow() => UtcNow;
    }

    private static DateTimeOffset UtcDeLocal(DateOnly fecha, TimeOnly hora)
    {
        var local = DateTime.SpecifyKind(fecha.ToDateTime(hora), DateTimeKind.Unspecified);
        var utc = TimeZoneInfo.ConvertTimeToUtc(local, ReservaRules.ZonaRestaurante);
        return new DateTimeOffset(utc, TimeSpan.Zero);
    }

    private static (ReservaService Service, AppDbContext Db, Seed Data, MutableClock Clock) CreateSut()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        var db = new AppDbContext(options);

        var rolAdmin = new Rol { Nombre = RolesSistema.Admin, Descripcion = "Admin" };
        var rolEmpleado = new Rol { Nombre = RolesSistema.Empleado, Descripcion = "Empleado" };
        var rolCliente = new Rol { Nombre = RolesSistema.Cliente, Descripcion = "Cliente" };
        db.Roles.AddRange(rolAdmin, rolEmpleado, rolCliente);
        db.SaveChanges();

        var admin = Usuario("Admin", "admin@test.local", rolAdmin);
        var empleado = Usuario("Empleado", "emp@test.local", rolEmpleado);
        var userA = Usuario("Ana", "ana@test.local", rolCliente);
        var userB = Usuario("Beto", "beto@test.local", rolCliente);
        db.Usuarios.AddRange(admin, empleado, userA, userB);
        db.SaveChanges();

        var clienteA = new Cliente
        {
            Nombre = "Ana",
            Telefono = "111",
            UsuarioId = userA.Id,
            Activo = true
        };
        var clienteB = new Cliente
        {
            Nombre = "Beto",
            Telefono = "222",
            UsuarioId = userB.Id,
            Activo = true
        };
        var inactivo = new Cliente
        {
            Nombre = "Inactivo",
            Telefono = "333",
            Activo = false
        };
        db.Clientes.AddRange(clienteA, clienteB, inactivo);

        var ambiente1 = new Ambiente { Nombre = "Ambiente 1", CapacidadMaxima = 100 };
        var ambiente2 = new Ambiente { Nombre = "Ambiente 2", CapacidadMaxima = 100 };
        db.Ambientes.AddRange(ambiente1, ambiente2);
        db.SaveChanges();

        // Mesas de Ambiente 1 suman 24: el cupo de reserva no depende de esa suma.
        db.Mesas.AddRange(
            new Mesa { Numero = 1, Capacidad = 2, Ubicacion = "Ventana", AmbienteId = ambiente1.Id },
            new Mesa { Numero = 2, Capacidad = 4, Ubicacion = "Salón", AmbienteId = ambiente1.Id },
            new Mesa { Numero = 3, Capacidad = 4, AmbienteId = ambiente1.Id },
            new Mesa { Numero = 4, Capacidad = 6, AmbienteId = ambiente1.Id },
            new Mesa { Numero = 5, Capacidad = 8, AmbienteId = ambiente1.Id });
        db.SaveChanges();

        var clock = new MutableClock { UtcNow = UtcDeLocal(Fecha, new TimeOnly(9, 0)) };
        var reservasRepo = new ReservaRepository(db);
        var eventosRepo = new EventoRepository(db);
        var disponibilidad = new DisponibilidadAmbienteService(reservasRepo, eventosRepo);
        var service = new ReservaService(
            reservasRepo,
            eventosRepo,
            new AmbienteRepository(db),
            new ClienteRepository(db),
            disponibilidad,
            new UnitOfWork(db),
            clock);

        var seed = new Seed(
            admin.Id,
            empleado.Id,
            userA.Id,
            userB.Id,
            clienteA.Id,
            clienteB.Id,
            inactivo.Id,
            ambiente1.Id,
            ambiente2.Id);

        return (service, db, seed, clock);
    }

    [Fact]
    public async Task Alta_26Personas_AunqueMesasSumenMenos_OkSiCupoAlcanza()
    {
        var (service, db, data, _) = CreateSut();
        var sumaMesas = await db.Mesas.Where(m => m.AmbienteId == data.Ambiente1Id).SumAsync(m => m.Capacidad);
        Assert.True(sumaMesas < 26);

        var creada = await CrearAsync(service, data, Doce, Trece, personas: 26);

        Assert.Equal(nameof(EstadoReserva.Confirmada), creada.Estado);
        Assert.Equal(26, creada.Personas);
        Assert.Equal(data.Ambiente1Id, creada.AmbienteId);
        Assert.Equal("Ambiente 1", creada.AmbienteNombre);
    }

    [Fact]
    public async Task Alta_AmbienteSinMesas_Ok()
    {
        var (service, _, data, _) = CreateSut();
        var creada = await service.CreateAsync(
            Request(data, Doce, Trece, personas: 10, clienteId: data.ClienteAId, ambienteId: data.Ambiente2Id),
            data.AdminId,
            RolesSistema.Admin);

        Assert.Equal(data.Ambiente2Id, creada.AmbienteId);
        Assert.Equal(nameof(EstadoReserva.Confirmada), creada.Estado);
    }

    [Fact]
    public async Task Alta_Personas101_400()
    {
        var (service, db, data, _) = CreateSut();

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            CrearAsync(service, data, Doce, Trece, personas: 101));

        Assert.Equal(400, ex.StatusCode);
        Assert.Equal(0, await db.Reservas.CountAsync());
    }

    [Fact]
    public async Task Solape_60Mas41_409()
    {
        var (service, db, data, _) = CreateSut();
        await CrearAsync(service, data, Doce, Trece, personas: 60);

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            CrearAsync(service, data, new TimeOnly(12, 30), TreceMedia, personas: 41));

        Assert.Equal(409, ex.StatusCode);
        Assert.Equal(
            "No hay capacidad libre en Ambiente 1 para 41 personas en ese horario. Quedan 40.",
            ex.Message);
        Assert.Equal(1, await db.Reservas.CountAsync());
    }

    [Fact]
    public async Task Solape_60Mas40_Ok()
    {
        var (service, _, data, _) = CreateSut();
        await CrearAsync(service, data, Doce, Trece, personas: 60);
        var segunda = await CrearAsync(service, data, Doce, Trece, personas: 40);

        Assert.Equal(nameof(EstadoReserva.Confirmada), segunda.Estado);
        Assert.Equal(40, segunda.Personas);
    }

    [Fact]
    public async Task ExtremosEnContacto_NoSolapa_Ok()
    {
        var (service, _, data, _) = CreateSut();
        await CrearAsync(service, data, Doce, Trece, personas: 80);
        var siguiente = await CrearAsync(service, data, Trece, Catorce, personas: 80);

        Assert.Equal(Trece, siguiente.HoraInicio);
        Assert.Equal(nameof(EstadoReserva.Confirmada), siguiente.Estado);
    }

    [Fact]
    public async Task Pico_NoSumaIngenua_60Cabe_61No()
    {
        var (service, db, data, _) = CreateSut();
        await CrearAsync(service, data, Doce, Trece, personas: 40);
        await CrearAsync(service, data, Trece, Catorce, personas: 40);

        var cabe = await CrearAsync(service, data, Doce, Catorce, personas: 60);
        Assert.Equal(60, cabe.Personas);
        Assert.Equal(3, await db.Reservas.CountAsync());
    }

    [Fact]
    public async Task Pico_NoSumaIngenua_61NoCabe()
    {
        var (service, db, data, _) = CreateSut();
        await CrearAsync(service, data, Doce, Trece, personas: 40);
        await CrearAsync(service, data, Trece, Catorce, personas: 40);

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            CrearAsync(service, data, Doce, Catorce, personas: 61));
        Assert.Equal(409, ex.StatusCode);
        Assert.Equal(
            "No hay capacidad libre en Ambiente 1 para 61 personas en ese horario. Quedan 60.",
            ex.Message);
        Assert.Equal(2, await db.Reservas.CountAsync());
    }

    [Fact]
    public async Task Franja_FinNoPosterior_400()
    {
        var (service, db, data, _) = CreateSut();

        var igual = await Assert.ThrowsAsync<AppException>(() =>
            CrearAsync(service, data, Trece, Trece));
        var invertida = await Assert.ThrowsAsync<AppException>(() =>
            CrearAsync(service, data, Catorce, Trece));

        Assert.Equal(400, igual.StatusCode);
        Assert.Equal(400, invertida.StatusCode);
        Assert.Equal(0, await db.Reservas.CountAsync());
    }

    [Fact]
    public async Task Cancelada_NoOcupaHorario_Ok()
    {
        var (service, _, data, _) = CreateSut();
        var original = await CrearAsync(service, data, Doce, Trece, personas: 80);
        await service.CambiarEstadoAsync(
            original.Id,
            new CambiarEstadoReservaRequest { Estado = nameof(EstadoReserva.Cancelada) },
            data.AdminId,
            RolesSistema.Admin);

        var nueva = await CrearAsync(service, data, Doce, Trece, personas: 80);
        Assert.Equal(nameof(EstadoReserva.Confirmada), nueva.Estado);
        Assert.NotEqual(original.Id, nueva.Id);
    }

    [Fact]
    public async Task Finalizada_NoOcupaHorario_Ok()
    {
        var (service, _, data, _) = CreateSut();
        var original = await CrearAsync(service, data, Doce, Trece, personas: 80);
        var finalizada = await service.CambiarEstadoAsync(
            original.Id,
            new CambiarEstadoReservaRequest { Estado = nameof(EstadoReserva.Finalizada) },
            data.EmpleadoId,
            RolesSistema.Empleado);

        Assert.Equal(nameof(EstadoReserva.Finalizada), finalizada.Estado);

        var nueva = await CrearAsync(service, data, new TimeOnly(12, 15), TreceMedia, personas: 80);
        Assert.Equal(nameof(EstadoReserva.Confirmada), nueva.Estado);
    }

    [Fact]
    public async Task Cliente_ListaSoloPropias_IgnoraFiltros()
    {
        var (service, _, data, _) = CreateSut();
        var propia = await service.CreateAsync(
            Request(data, Doce, Trece, personas: 2),
            data.UsuarioClienteAId,
            RolesSistema.Cliente);
        await service.CreateAsync(
            Request(data, Doce, Trece, personas: 2, clienteId: data.ClienteBId),
            data.AdminId,
            RolesSistema.Admin);

        Assert.Equal(data.ClienteAId, propia.ClienteId);

        var list = await service.ListAsync(
            new ReservaFilterQuery
            {
                Fecha = Fecha,
                AmbienteId = data.Ambiente2Id,
                ClienteId = data.ClienteBId,
                HoraDesde = Catorce,
                HoraHasta = new TimeOnly(15, 0)
            },
            data.UsuarioClienteAId,
            RolesSistema.Cliente);

        var unica = Assert.Single(list);
        Assert.Equal(propia.Id, unica.Id);
    }

    [Fact]
    public async Task Cliente_Ajena403_NoFinaliza_CancelaPropia()
    {
        var (service, db, data, _) = CreateSut();
        var ajena = await service.CreateAsync(
            Request(data, Doce, Trece, personas: 3, clienteId: data.ClienteBId),
            data.AdminId,
            RolesSistema.Admin);
        var propia = await service.CreateAsync(
            Request(data, Doce, Trece, personas: 2),
            data.UsuarioClienteAId,
            RolesSistema.Cliente);

        var verAjena = await Assert.ThrowsAsync<AppException>(() =>
            service.GetByIdAsync(ajena.Id, data.UsuarioClienteAId, RolesSistema.Cliente));
        Assert.Equal(403, verAjena.StatusCode);

        var porOtro = await Assert.ThrowsAsync<AppException>(() =>
            service.CreateAsync(
                Request(data, Catorce, new TimeOnly(15, 0), personas: 1, clienteId: data.ClienteBId),
                data.UsuarioClienteAId,
                RolesSistema.Cliente));
        Assert.Equal(403, porOtro.StatusCode);

        var finalizar = await Assert.ThrowsAsync<AppException>(() =>
            service.CambiarEstadoAsync(
                propia.Id,
                new CambiarEstadoReservaRequest { Estado = nameof(EstadoReserva.Finalizada) },
                data.UsuarioClienteAId,
                RolesSistema.Cliente));
        Assert.Equal(403, finalizar.StatusCode);
        Assert.Equal(
            EstadoReserva.Confirmada,
            (await db.Reservas.FirstAsync(r => r.Id == propia.Id)).Estado);

        var cancelada = await service.CambiarEstadoAsync(
            propia.Id,
            new CambiarEstadoReservaRequest { Estado = nameof(EstadoReserva.Cancelada) },
            data.UsuarioClienteAId,
            RolesSistema.Cliente);
        Assert.Equal(nameof(EstadoReserva.Cancelada), cancelada.Estado);

        Assert.NotNull(await service.GetByIdAsync(ajena.Id, data.AdminId, RolesSistema.Admin));
        Assert.Null(await service.GetByIdAsync(9999, data.AdminId, RolesSistema.Admin));
    }

    [Fact]
    public async Task Staff_FechaObligatoria_YFiltraPorAmbiente()
    {
        var (service, _, data, _) = CreateSut();
        await CrearAsync(service, data, Doce, Trece, personas: 2);
        await service.CreateAsync(
            Request(data, Doce, Trece, personas: 3, clienteId: data.ClienteAId, ambienteId: data.Ambiente2Id),
            data.AdminId,
            RolesSistema.Admin);

        var sinFecha = await Assert.ThrowsAsync<AppException>(() =>
            service.ListAsync(new ReservaFilterQuery(), data.EmpleadoId, RolesSistema.Empleado));
        Assert.Equal(400, sinFecha.StatusCode);

        var delDia = await service.ListAsync(
            new ReservaFilterQuery { Fecha = Fecha },
            data.AdminId,
            RolesSistema.Admin);
        Assert.Equal(2, delDia.Count);

        var deAmbiente = await service.ListAsync(
            new ReservaFilterQuery { Fecha = Fecha, AmbienteId = data.Ambiente2Id },
            data.EmpleadoId,
            RolesSistema.Empleado);
        var unica = Assert.Single(deAmbiente);
        Assert.Equal(data.Ambiente2Id, unica.AmbienteId);

        var invalido = await Assert.ThrowsAsync<AppException>(() =>
            service.ListAsync(
                new ReservaFilterQuery { Fecha = Fecha, AmbienteId = 0 },
                data.AdminId,
                RolesSistema.Admin));
        var inexistente = await Assert.ThrowsAsync<AppException>(() =>
            service.ListAsync(
                new ReservaFilterQuery { Fecha = Fecha, AmbienteId = 9999 },
                data.AdminId,
                RolesSistema.Admin));
        Assert.Equal(400, invalido.StatusCode);
        Assert.Equal(400, inexistente.StatusCode);
    }

    [Fact]
    public async Task Staff_ClienteInactivoOSinId_400()
    {
        var (service, _, data, _) = CreateSut();

        var sinId = await Assert.ThrowsAsync<AppException>(() =>
            service.CreateAsync(
                Request(data, Doce, Trece),
                data.AdminId,
                RolesSistema.Admin));
        var inactivo = await Assert.ThrowsAsync<AppException>(() =>
            service.CreateAsync(
                Request(data, Doce, Trece, clienteId: data.ClienteInactivoId),
                data.EmpleadoId,
                RolesSistema.Empleado));

        Assert.Equal(400, sinId.StatusCode);
        Assert.Equal(400, inactivo.StatusCode);
    }

    [Fact]
    public async Task Editar_MismoHorarioPropio_200_YAutoExclusion()
    {
        var (service, _, data, _) = CreateSut();
        var original = await CrearAsync(service, data, Doce, Trece, personas: 80);

        var editada = await service.UpdateAsync(
            original.Id,
            UpdateRequest(data, Doce, Trece, personas: 90, clienteId: data.ClienteAId),
            data.AdminId,
            RolesSistema.Admin);

        Assert.Equal(original.Id, editada.Id);
        Assert.Equal(90, editada.Personas);
        Assert.Equal(nameof(EstadoReserva.Confirmada), editada.Estado);
        Assert.Equal(Doce, editada.HoraInicio);
        Assert.Equal(Trece, editada.HoraFin);
    }

    [Fact]
    public async Task Editar_SolapeConOtraConfirmada_409()
    {
        var (service, db, data, _) = CreateSut();
        var primera = await CrearAsync(service, data, Doce, Trece, personas: 60);
        var segunda = await CrearAsync(service, data, Trece, Catorce, personas: 20);

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            service.UpdateAsync(
                segunda.Id,
                UpdateRequest(data, new TimeOnly(12, 30), TreceMedia, personas: 50, clienteId: data.ClienteAId),
                data.EmpleadoId,
                RolesSistema.Empleado));

        Assert.Equal(409, ex.StatusCode);
        var persistida = await db.Reservas.FirstAsync(r => r.Id == segunda.Id);
        Assert.Equal(Trece, persistida.HoraInicio);
        Assert.Equal(primera.Id, (await db.Reservas.FirstAsync(r => r.Id == primera.Id)).Id);
    }

    [Fact]
    public async Task Editar_PersonasSinCupo_409_NoPisaPersonas()
    {
        var (service, db, data, _) = CreateSut();
        await CrearAsync(service, data, Doce, Trece, personas: 60);
        var original = await CrearAsync(service, data, Doce, Trece, personas: 20);

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            service.UpdateAsync(
                original.Id,
                UpdateRequest(data, Doce, Trece, personas: 50, clienteId: data.ClienteAId),
                data.AdminId,
                RolesSistema.Admin));

        Assert.Equal(409, ex.StatusCode);
        var persistida = await db.Reservas.FirstAsync(r => r.Id == original.Id);
        Assert.Equal(20, persistida.Personas);
    }

    [Fact]
    public async Task Editar_CanceladaOFinalizada_409()
    {
        var (service, _, data, _) = CreateSut();
        var cancelada = await CrearAsync(service, data, Doce, Trece);
        await service.CambiarEstadoAsync(
            cancelada.Id,
            new CambiarEstadoReservaRequest { Estado = nameof(EstadoReserva.Cancelada) },
            data.AdminId,
            RolesSistema.Admin);

        var finalizada = await CrearAsync(service, data, Doce, Trece, personas: 2);
        await service.CambiarEstadoAsync(
            finalizada.Id,
            new CambiarEstadoReservaRequest { Estado = nameof(EstadoReserva.Finalizada) },
            data.EmpleadoId,
            RolesSistema.Empleado);

        var exCancelada = await Assert.ThrowsAsync<AppException>(() =>
            service.UpdateAsync(
                cancelada.Id,
                UpdateRequest(data, Catorce, new TimeOnly(15, 0), clienteId: data.ClienteAId),
                data.AdminId,
                RolesSistema.Admin));
        var exFinalizada = await Assert.ThrowsAsync<AppException>(() =>
            service.UpdateAsync(
                finalizada.Id,
                UpdateRequest(data, Catorce, new TimeOnly(15, 0), personas: 2, clienteId: data.ClienteAId),
                data.AdminId,
                RolesSistema.Admin));

        Assert.Equal(409, exCancelada.StatusCode);
        Assert.Equal(409, exFinalizada.StatusCode);
    }

    [Fact]
    public async Task Editar_ClientePropiaOk_Ajena403_NoCambiaClienteId()
    {
        var (service, _, data, _) = CreateSut();
        var propia = await service.CreateAsync(
            Request(data, Doce, Trece, personas: 2),
            data.UsuarioClienteAId,
            RolesSistema.Cliente);
        var ajena = await service.CreateAsync(
            Request(data, Doce, Trece, personas: 3, clienteId: data.ClienteBId),
            data.AdminId,
            RolesSistema.Admin);

        var editada = await service.UpdateAsync(
            propia.Id,
            UpdateRequest(data, Catorce, new TimeOnly(15, 0), personas: 2),
            data.UsuarioClienteAId,
            RolesSistema.Cliente);
        Assert.Equal(Catorce, editada.HoraInicio);
        Assert.Equal(data.ClienteAId, editada.ClienteId);

        var ajenaEx = await Assert.ThrowsAsync<AppException>(() =>
            service.UpdateAsync(
                ajena.Id,
                UpdateRequest(data, Catorce, new TimeOnly(15, 0), clienteId: data.ClienteAId),
                data.UsuarioClienteAId,
                RolesSistema.Cliente));
        Assert.Equal(403, ajenaEx.StatusCode);

        var otroCliente = await Assert.ThrowsAsync<AppException>(() =>
            service.UpdateAsync(
                propia.Id,
                UpdateRequest(data, Catorce, new TimeOnly(15, 0), personas: 2, clienteId: data.ClienteBId),
                data.UsuarioClienteAId,
                RolesSistema.Cliente));
        Assert.Equal(403, otroCliente.StatusCode);
    }

    [Fact]
    public async Task Staff_EditaCualquierConfirmada_CambiaCliente()
    {
        var (service, _, data, _) = CreateSut();
        var original = await CrearAsync(service, data, Doce, Trece);

        var editada = await service.UpdateAsync(
            original.Id,
            UpdateRequest(data, Doce, Trece, personas: 2, clienteId: data.ClienteBId),
            data.EmpleadoId,
            RolesSistema.Empleado);

        Assert.Equal(data.ClienteBId, editada.ClienteId);
        Assert.Equal("Beto", editada.ClienteNombre);
    }

    [Fact]
    public async Task Vencida_ConfirmadaPasaAFinalizada_AlConsultarYListar()
    {
        var (service, db, data, clock) = CreateSut();
        var creada = await CrearAsync(service, data, Doce, Trece);

        clock.UtcNow = UtcDeLocal(Fecha, Trece);

        var porId = await service.GetByIdAsync(creada.Id, data.AdminId, RolesSistema.Admin);
        Assert.NotNull(porId);
        Assert.Equal(nameof(EstadoReserva.Finalizada), porId!.Estado);
        Assert.Equal(
            EstadoReserva.Finalizada,
            (await db.Reservas.FirstAsync(r => r.Id == creada.Id)).Estado);

        var otra = await CrearDirectoAsync(db, data, Doce, TreceMedia, EstadoReserva.Confirmada);
        clock.UtcNow = UtcDeLocal(Fecha, TreceMedia);
        var lista = await service.ListAsync(
            new ReservaFilterQuery { Fecha = Fecha },
            data.AdminId,
            RolesSistema.Admin);
        Assert.Contains(lista, r => r.Id == otra.Id && r.Estado == nameof(EstadoReserva.Finalizada));
    }

    [Fact]
    public async Task CanceladaVencida_QuedaIntacta()
    {
        var (service, db, data, clock) = CreateSut();
        var original = await CrearAsync(service, data, Doce, Trece);
        await service.CambiarEstadoAsync(
            original.Id,
            new CambiarEstadoReservaRequest { Estado = nameof(EstadoReserva.Cancelada) },
            data.AdminId,
            RolesSistema.Admin);

        clock.UtcNow = UtcDeLocal(Fecha, Catorce);

        var consultada = await service.GetByIdAsync(original.Id, data.AdminId, RolesSistema.Admin);
        Assert.Equal(nameof(EstadoReserva.Cancelada), consultada!.Estado);
        Assert.Equal(
            EstadoReserva.Cancelada,
            (await db.Reservas.FirstAsync(r => r.Id == original.Id)).Estado);
    }

    [Fact]
    public async Task AltaOEdicion_HoraFinYaCumplida_400()
    {
        var (service, db, data, clock) = CreateSut();
        var vigente = await CrearAsync(service, data, Catorce, new TimeOnly(15, 0));

        clock.UtcNow = UtcDeLocal(Fecha, Trece);

        var alta = await Assert.ThrowsAsync<AppException>(() =>
            CrearAsync(service, data, Doce, Trece, personas: 2));
        Assert.Equal(400, alta.StatusCode);

        var edicion = await Assert.ThrowsAsync<AppException>(() =>
            service.UpdateAsync(
                vigente.Id,
                UpdateRequest(data, Doce, Trece, clienteId: data.ClienteAId),
                data.AdminId,
                RolesSistema.Admin));
        Assert.Equal(400, edicion.StatusCode);
        Assert.Equal(Catorce, (await db.Reservas.FirstAsync(r => r.Id == vigente.Id)).HoraInicio);
    }

    [Fact]
    public async Task Staff_FinalizaAMano_ConfirmadaVigente()
    {
        var (service, _, data, clock) = CreateSut();
        var original = await CrearAsync(service, data, Doce, Trece);
        clock.UtcNow = UtcDeLocal(Fecha, new TimeOnly(12, 30));

        var finalizada = await service.CambiarEstadoAsync(
            original.Id,
            new CambiarEstadoReservaRequest { Estado = nameof(EstadoReserva.Finalizada) },
            data.AdminId,
            RolesSistema.Admin);

        Assert.Equal(nameof(EstadoReserva.Finalizada), finalizada.Estado);
    }

    [Fact]
    public async Task AntesDeHoraFin_SigueConfirmada()
    {
        var (service, _, data, clock) = CreateSut();
        var creada = await CrearAsync(service, data, Doce, Trece);
        clock.UtcNow = UtcDeLocal(Fecha, new TimeOnly(12, 59));

        var consultada = await service.GetByIdAsync(creada.Id, data.AdminId, RolesSistema.Admin);
        Assert.Equal(nameof(EstadoReserva.Confirmada), consultada!.Estado);
    }

    [Fact]
    public async Task Staff_FiltraPorClienteId()
    {
        var (service, _, data, _) = CreateSut();
        await CrearAsync(service, data, Doce, Trece, personas: 2);
        await service.CreateAsync(
            Request(data, Doce, Trece, personas: 3, clienteId: data.ClienteBId),
            data.AdminId,
            RolesSistema.Admin);

        var todos = await service.ListAsync(
            new ReservaFilterQuery { Fecha = Fecha },
            data.EmpleadoId,
            RolesSistema.Empleado);
        Assert.Equal(2, todos.Count);

        var deA = await service.ListAsync(
            new ReservaFilterQuery { Fecha = Fecha, ClienteId = data.ClienteAId },
            data.AdminId,
            RolesSistema.Admin);
        var unica = Assert.Single(deA);
        Assert.Equal(data.ClienteAId, unica.ClienteId);

        var sinReservas = await service.ListAsync(
            new ReservaFilterQuery { Fecha = Fecha, ClienteId = data.ClienteInactivoId },
            data.EmpleadoId,
            RolesSistema.Empleado);
        Assert.Empty(sinReservas);
    }

    [Fact]
    public async Task Staff_ClienteIdInvalidoOInexistente_400()
    {
        var (service, _, data, _) = CreateSut();

        var cero = await Assert.ThrowsAsync<AppException>(() =>
            service.ListAsync(
                new ReservaFilterQuery { Fecha = Fecha, ClienteId = 0 },
                data.AdminId,
                RolesSistema.Admin));
        var negativo = await Assert.ThrowsAsync<AppException>(() =>
            service.ListAsync(
                new ReservaFilterQuery { Fecha = Fecha, ClienteId = -3 },
                data.EmpleadoId,
                RolesSistema.Empleado));
        var inexistente = await Assert.ThrowsAsync<AppException>(() =>
            service.ListAsync(
                new ReservaFilterQuery { Fecha = Fecha, ClienteId = 9999 },
                data.AdminId,
                RolesSistema.Admin));

        Assert.Equal(400, cero.StatusCode);
        Assert.Equal(400, negativo.StatusCode);
        Assert.Equal(400, inexistente.StatusCode);
    }

    [Fact]
    public async Task Staff_ClienteInactivoConReserva_200()
    {
        var (service, db, data, _) = CreateSut();
        await CrearDirectoClienteAsync(
            db,
            data,
            data.ClienteInactivoId,
            Doce,
            Trece,
            EstadoReserva.Confirmada);

        var lista = await service.ListAsync(
            new ReservaFilterQuery { Fecha = Fecha, ClienteId = data.ClienteInactivoId },
            data.AdminId,
            RolesSistema.Admin);

        var unica = Assert.Single(lista);
        Assert.Equal(data.ClienteInactivoId, unica.ClienteId);
    }

    [Fact]
    public async Task Staff_FiltraPorHoras_SolapeSinContacto()
    {
        var (service, _, data, _) = CreateSut();
        var primera = await CrearAsync(service, data, Doce, Trece);
        var segunda = await CrearAsync(service, data, Trece, Catorce);

        var dia = await service.ListAsync(
            new ReservaFilterQuery { Fecha = Fecha },
            data.EmpleadoId,
            RolesSistema.Empleado);
        Assert.Equal(2, dia.Count);

        var soloDesde = await service.ListAsync(
            new ReservaFilterQuery { Fecha = Fecha, HoraDesde = new TimeOnly(12, 30) },
            data.AdminId,
            RolesSistema.Admin);
        Assert.Equal(2, soloDesde.Count);

        var desdeEnFin = await service.ListAsync(
            new ReservaFilterQuery { Fecha = Fecha, HoraDesde = Trece },
            data.EmpleadoId,
            RolesSistema.Empleado);
        var despuesDeTrece = Assert.Single(desdeEnFin);
        Assert.Equal(segunda.Id, despuesDeTrece.Id);

        var soloHasta = await service.ListAsync(
            new ReservaFilterQuery { Fecha = Fecha, HoraHasta = Trece },
            data.AdminId,
            RolesSistema.Admin);
        var antesDeTrece = Assert.Single(soloHasta);
        Assert.Equal(primera.Id, antesDeTrece.Id);

        var franja = await service.ListAsync(
            new ReservaFilterQuery
            {
                Fecha = Fecha,
                HoraDesde = new TimeOnly(12, 30),
                HoraHasta = new TimeOnly(13, 30)
            },
            data.EmpleadoId,
            RolesSistema.Empleado);
        Assert.Equal(2, franja.Count);

        var contactoHasta = await service.ListAsync(
            new ReservaFilterQuery { Fecha = Fecha, HoraDesde = Doce, HoraHasta = Trece },
            data.AdminId,
            RolesSistema.Admin);
        var soloPrimera = Assert.Single(contactoHasta);
        Assert.Equal(primera.Id, soloPrimera.Id);
    }

    [Fact]
    public async Task Staff_HoraHastaNoPosterior_400()
    {
        var (service, _, data, _) = CreateSut();

        var iguales = await Assert.ThrowsAsync<AppException>(() =>
            service.ListAsync(
                new ReservaFilterQuery { Fecha = Fecha, HoraDesde = Trece, HoraHasta = Trece },
                data.AdminId,
                RolesSistema.Admin));
        var invertidas = await Assert.ThrowsAsync<AppException>(() =>
            service.ListAsync(
                new ReservaFilterQuery { Fecha = Fecha, HoraDesde = Catorce, HoraHasta = Trece },
                data.EmpleadoId,
                RolesSistema.Empleado));

        Assert.Equal(400, iguales.StatusCode);
        Assert.Equal(400, invertidas.StatusCode);
        Assert.Equal("Hora hasta debe ser posterior a Hora desde.", iguales.Message);
    }

    [Fact]
    public async Task Alta_EventoConfirmadoSuperpuestoSinCupo_409()
    {
        var (service, db, data, _) = CreateSut();
        db.Eventos.Add(new Evento
        {
            ClienteId = data.ClienteAId,
            AmbienteId = data.Ambiente1Id,
            Fecha = Fecha,
            HoraInicio = Doce,
            HoraFin = Trece,
            Personas = 70,
            Estado = EstadoReserva.Confirmada,
            CreadoPorUsuarioId = data.AdminId,
            FechaCreacion = DateTime.UtcNow
        });
        await db.SaveChangesAsync();

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            CrearAsync(service, data, new TimeOnly(12, 30), TreceMedia, personas: 31));

        Assert.Equal(409, ex.StatusCode);
        Assert.Contains("No hay capacidad libre en Ambiente 1", ex.Message);
        Assert.Equal(0, await db.Reservas.CountAsync());
    }

    [Fact]
    public async Task Alta_EventoCanceladoNoOcupa_Ok()
    {
        var (service, db, data, _) = CreateSut();
        db.Eventos.Add(new Evento
        {
            ClienteId = data.ClienteAId,
            AmbienteId = data.Ambiente1Id,
            Fecha = Fecha,
            HoraInicio = Doce,
            HoraFin = Trece,
            Personas = 80,
            Estado = EstadoReserva.Cancelada,
            CreadoPorUsuarioId = data.AdminId,
            FechaCreacion = DateTime.UtcNow
        });
        await db.SaveChangesAsync();

        var reserva = await CrearAsync(service, data, Doce, Trece, personas: 80);
        Assert.Equal(nameof(EstadoReserva.Confirmada), reserva.Estado);
    }

    [Fact]
    public async Task Disponibilidad_AlcanzaTrueOFalse_Sin409()
    {
        var (service, _, data, _) = CreateSut();
        await CrearAsync(service, data, Doce, Trece, personas: 60);

        var alcanza = await service.ConsultarDisponibilidadAsync(
            data.Ambiente1Id, 40, Fecha, Doce, Trece, excluirReservaId: null);
        Assert.True(alcanza.Alcanza);
        Assert.Equal(60, alcanza.PersonasOcupadas);
        Assert.Equal(40, alcanza.CapacidadDisponible);

        var noAlcanza = await service.ConsultarDisponibilidadAsync(
            data.Ambiente1Id, 41, Fecha, Doce, Trece, excluirReservaId: null);
        Assert.False(noAlcanza.Alcanza);
        Assert.Equal(40, noAlcanza.CapacidadDisponible);
    }

    [Fact]
    public async Task Disponibilidad_EdicionExcluyeLaPropia()
    {
        var (service, _, data, _) = CreateSut();
        var propia = await CrearAsync(service, data, Doce, Trece, personas: 80);

        var preview = await service.ConsultarDisponibilidadAsync(
            data.Ambiente1Id, 90, Fecha, Doce, Trece, excluirReservaId: propia.Id);

        Assert.True(preview.Alcanza);
        Assert.Equal(0, preview.PersonasOcupadas);
        Assert.Equal(100, preview.CapacidadDisponible);
    }

    private static async Task<Reserva> CrearDirectoClienteAsync(
        AppDbContext db,
        Seed data,
        int clienteId,
        TimeOnly inicio,
        TimeOnly fin,
        EstadoReserva estado)
    {
        var reserva = new Reserva
        {
            ClienteId = clienteId,
            AmbienteId = data.Ambiente1Id,
            Fecha = Fecha,
            HoraInicio = inicio,
            HoraFin = fin,
            Personas = 2,
            Estado = estado,
            CreadoPorUsuarioId = data.AdminId,
            FechaCreacion = DateTime.UtcNow
        };
        db.Reservas.Add(reserva);
        await db.SaveChangesAsync();
        return reserva;
    }

    private static async Task<Reserva> CrearDirectoAsync(
        AppDbContext db,
        Seed data,
        TimeOnly inicio,
        TimeOnly fin,
        EstadoReserva estado)
    {
        var reserva = new Reserva
        {
            ClienteId = data.ClienteAId,
            AmbienteId = data.Ambiente1Id,
            Fecha = Fecha,
            HoraInicio = inicio,
            HoraFin = fin,
            Personas = 2,
            Estado = estado,
            CreadoPorUsuarioId = data.AdminId,
            FechaCreacion = DateTime.UtcNow
        };
        db.Reservas.Add(reserva);
        await db.SaveChangesAsync();
        return reserva;
    }

    private static UpdateReservaRequest UpdateRequest(
        Seed data,
        TimeOnly inicio,
        TimeOnly fin,
        int personas = 2,
        int? clienteId = null)
        => new()
        {
            AmbienteId = data.Ambiente1Id,
            Fecha = Fecha,
            HoraInicio = inicio,
            HoraFin = fin,
            Personas = personas,
            ClienteId = clienteId
        };

    private static Task<ReservaDto> CrearAsync(
        ReservaService service,
        Seed data,
        TimeOnly inicio,
        TimeOnly fin,
        int personas = 2)
        => service.CreateAsync(
            Request(data, inicio, fin, personas, data.ClienteAId),
            data.AdminId,
            RolesSistema.Admin);

    private static CreateReservaRequest Request(
        Seed data,
        TimeOnly inicio,
        TimeOnly fin,
        int personas = 2,
        int? clienteId = null,
        int? ambienteId = null)
        => new()
        {
            AmbienteId = ambienteId ?? data.Ambiente1Id,
            Fecha = Fecha,
            HoraInicio = inicio,
            HoraFin = fin,
            Personas = personas,
            ClienteId = clienteId
        };

    private static Usuario Usuario(string nombre, string email, Rol rol) => new()
    {
        Nombre = nombre,
        Email = email,
        PasswordHash = "x",
        RolId = rol.Id,
        Estado = UsuarioEstado.Activo,
        Rol = rol
    };
}
