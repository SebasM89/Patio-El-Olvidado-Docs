using Microsoft.EntityFrameworkCore;
using PatioElOlvidado.Application.Common;
using PatioElOlvidado.Application.DTOs.Eventos;
using PatioElOlvidado.Application.DTOs.Reservas;
using PatioElOlvidado.Application.Services;
using PatioElOlvidado.Domain.Constants;
using PatioElOlvidado.Domain.Entities;
using PatioElOlvidado.Domain.Enums;
using PatioElOlvidado.Infrastructure.Persistence;
using PatioElOlvidado.Infrastructure.Repositories;

namespace PatioElOlvidado.Application.Tests;

public class EventoServiceTests
{
    private static readonly DateOnly Fecha = new(2026, 9, 26);
    private static readonly TimeOnly Doce = new(12, 0);
    private static readonly TimeOnly Trece = new(13, 0);
    private static readonly TimeOnly TreceMedia = new(13, 30);
    private static readonly TimeOnly Catorce = new(14, 0);

    private sealed record Seed(
        int AdminId,
        int ClienteAId,
        int ClienteInactivoId,
        int Ambiente1Id,
        int Ambiente2Id,
        int MesaAmbiente1Cap2Id,
        int MesaAmbiente1Cap4Id,
        int MesaAmbiente2Cap6Id);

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

    private static (EventoService Service, ReservaService Reservas, AppDbContext Db, Seed Data, MutableClock Clock) CreateSut()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        var db = new AppDbContext(options);

        var rolAdmin = new Rol { Nombre = RolesSistema.Admin, Descripcion = "Admin" };
        db.Roles.Add(rolAdmin);
        db.SaveChanges();

        var admin = new Usuario
        {
            Nombre = "Admin",
            Email = "admin@test.local",
            PasswordHash = "x",
            RolId = rolAdmin.Id,
            Estado = UsuarioEstado.Activo,
            Rol = rolAdmin
        };
        db.Usuarios.Add(admin);
        db.SaveChanges();

        var clienteA = new Cliente { Nombre = "Ana", Telefono = "111", Activo = true };
        var inactivo = new Cliente { Nombre = "Inactivo", Telefono = "333", Activo = false };
        db.Clientes.AddRange(clienteA, inactivo);

        var ambiente1 = new Ambiente { Nombre = "Ambiente 1", CapacidadMaxima = 100 };
        var ambiente2 = new Ambiente { Nombre = "Ambiente 2", CapacidadMaxima = 100 };
        db.Ambientes.AddRange(ambiente1, ambiente2);
        db.SaveChanges();

        var mesa2 = new Mesa { Numero = 1, Capacidad = 2, AmbienteId = ambiente1.Id };
        var mesa4 = new Mesa { Numero = 2, Capacidad = 4, AmbienteId = ambiente1.Id };
        var mesa6 = new Mesa { Numero = 5, Capacidad = 6, AmbienteId = ambiente2.Id };
        db.Mesas.AddRange(mesa2, mesa4, mesa6);
        db.SaveChanges();

        var clock = new MutableClock { UtcNow = UtcDeLocal(Fecha, new TimeOnly(9, 0)) };
        var eventos = new EventoService(
            new EventoRepository(db),
            new ReservaRepository(db),
            new MesaRepository(db),
            new AmbienteRepository(db),
            new ClienteRepository(db),
            new UnitOfWork(db),
            clock);
        var reservas = new ReservaService(
            new ReservaRepository(db),
            new EventoRepository(db),
            new MesaRepository(db),
            new AmbienteRepository(db),
            new ClienteRepository(db),
            new UnitOfWork(db),
            clock);

        var seed = new Seed(
            admin.Id,
            clienteA.Id,
            inactivo.Id,
            ambiente1.Id,
            ambiente2.Id,
            mesa2.Id,
            mesa4.Id,
            mesa6.Id);

        return (eventos, reservas, db, seed, clock);
    }

    [Fact]
    public async Task Alta_PersonasAmbienteYMesas_ConfirmadaSinFilaReserva()
    {
        var (service, _, db, data, _) = CreateSut();

        var creado = await service.CreateAsync(Request(data, Doce, Trece, 4), data.AdminId, RolesSistema.Admin);

        Assert.Equal(nameof(EstadoReserva.Confirmada), creado.Estado);
        Assert.Equal(data.Ambiente1Id, creado.AmbienteId);
        Assert.Equal("Ambiente 1", creado.AmbienteNombre);
        Assert.Equal(100, creado.AmbienteCapacidadMaxima);
        Assert.Equal(4, creado.CapacidadTotal);
        Assert.Equal(1, await db.Eventos.CountAsync());
        Assert.Equal(0, await db.Reservas.CountAsync());
    }

    [Fact]
    public async Task Alta_PersonasMayorA100_400()
    {
        var (service, _, _, data, _) = CreateSut();

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            service.CreateAsync(Request(data, Doce, Trece, 101), data.AdminId, RolesSistema.Admin));

        Assert.Equal(400, ex.StatusCode);
    }

    [Fact]
    public async Task Alta_PersonasMayorQueSumaMesas_409()
    {
        var (service, _, _, data, _) = CreateSut();

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            service.CreateAsync(Request(data, Doce, Trece, 7), data.AdminId, RolesSistema.Admin));

        Assert.Equal(409, ex.StatusCode);
        Assert.Contains("No hay mesas libres", ex.Message);
    }

    [Fact]
    public async Task Alta_AmbienteSinMesas_400()
    {
        var (service, _, db, data, _) = CreateSut();
        var vacio = new Ambiente { Nombre = "Ambiente vacío", CapacidadMaxima = 100 };
        db.Ambientes.Add(vacio);
        await db.SaveChangesAsync();
        var request = Request(data, Doce, Trece, 4);
        request.AmbienteId = vacio.Id;

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            service.CreateAsync(request, data.AdminId, RolesSistema.Admin));

        Assert.Equal(400, ex.StatusCode);
        Assert.Contains("no tiene mesas", ex.Message);
    }

    [Fact]
    public async Task Alta_AmbienteInexistente_400()
    {
        var (service, _, _, data, _) = CreateSut();
        var request = Request(data, Doce, Trece, 2);
        request.AmbienteId = 999;

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            service.CreateAsync(request, data.AdminId, RolesSistema.Admin));

        Assert.Equal(400, ex.StatusCode);
    }

    [Fact]
    public async Task Alta_Cliente_403()
    {
        var (service, _, _, data, _) = CreateSut();

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            service.CreateAsync(Request(data, Doce, Trece, 2), data.AdminId, RolesSistema.Cliente));

        Assert.Equal(403, ex.StatusCode);
    }

    [Fact]
    public async Task Solape_MismaMesaConOtroEvento_409()
    {
        var (service, _, db, data, _) = CreateSut();
        await service.CreateAsync(Request(data, Doce, Trece, 6), data.AdminId, RolesSistema.Admin);

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            service.CreateAsync(
                Request(data, new TimeOnly(12, 30), TreceMedia, 2),
                data.AdminId,
                RolesSistema.Admin));

        Assert.Equal(409, ex.StatusCode);
        Assert.Equal(1, await db.Eventos.CountAsync());
    }

    [Fact]
    public async Task Solape_MismaMesaConReservaConfirmada_409()
    {
        var (service, reservas, db, data, _) = CreateSut();
        await reservas.CreateAsync(
            new CreateReservaRequest
            {
                AmbienteId = data.Ambiente1Id,
                Fecha = Fecha,
                HoraInicio = Doce,
                HoraFin = Trece,
                Personas = 6,
                ClienteId = data.ClienteAId
            },
            data.AdminId,
            RolesSistema.Admin);

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            service.CreateAsync(
                Request(data, new TimeOnly(12, 30), TreceMedia, 2),
                data.AdminId,
                RolesSistema.Admin));

        Assert.Equal(409, ex.StatusCode);
        Assert.Equal(0, await db.Eventos.CountAsync());
    }

    [Fact]
    public async Task ExtremosEnContacto_NoSolapa_Ok()
    {
        var (service, _, _, data, _) = CreateSut();
        await service.CreateAsync(Request(data, Doce, Trece, 3), data.AdminId, RolesSistema.Admin);
        var siguiente = await service.CreateAsync(
            Request(data, Trece, Catorce, 3),
            data.AdminId,
            RolesSistema.Admin);

        Assert.Equal(Trece, siguiente.HoraInicio);
    }

    [Fact]
    public async Task OtraMesaDelMismoAmbiente_MismaHora_Ok()
    {
        var (service, _, _, data, _) = CreateSut();
        await service.CreateAsync(Request(data, Doce, Trece, 2), data.AdminId, RolesSistema.Admin);
        var otro = await service.CreateAsync(
            Request(data, Doce, Trece, 3),
            data.AdminId,
            RolesSistema.Admin);

        Assert.Equal(nameof(EstadoReserva.Confirmada), otro.Estado);
    }

    [Fact]
    public async Task Listar_SinFecha_400()
    {
        var (service, _, _, _, _) = CreateSut();

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            service.ListAsync(new EventoFilterQuery(), RolesSistema.Admin));

        Assert.Equal(400, ex.StatusCode);
    }

    [Fact]
    public async Task Editar_Cancelada_409()
    {
        var (service, _, _, data, _) = CreateSut();
        var creado = await service.CreateAsync(
            Request(data, Doce, Trece, 3),
            data.AdminId,
            RolesSistema.Admin);
        await service.CambiarEstadoAsync(
            creado.Id,
            new CambiarEstadoEventoRequest { Estado = nameof(EstadoReserva.Cancelada) },
            RolesSistema.Admin);

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            service.UpdateAsync(
                creado.Id,
                UpdateFrom(Request(data, Doce, Trece, 3)),
                RolesSistema.Admin));

        Assert.Equal(409, ex.StatusCode);
    }

    [Fact]
    public async Task Barrido_HoraFinCumplida_PasaAFinalizada()
    {
        var (service, _, db, data, clock) = CreateSut();
        var creado = await service.CreateAsync(
            Request(data, Doce, Trece, 3),
            data.AdminId,
            RolesSistema.Admin);

        clock.UtcNow = UtcDeLocal(Fecha, Trece);
        var listado = await service.ListAsync(new EventoFilterQuery { Fecha = Fecha }, RolesSistema.Admin);

        Assert.Equal(nameof(EstadoReserva.Finalizada), listado.Single(e => e.Id == creado.Id).Estado);
        Assert.Equal(EstadoReserva.Finalizada, (await db.Eventos.SingleAsync()).Estado);
    }

    [Fact]
    public async Task Alta_HoraFinYaCumplida_400()
    {
        var (service, _, _, data, clock) = CreateSut();
        clock.UtcNow = UtcDeLocal(Fecha, Trece);

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            service.CreateAsync(Request(data, Doce, Trece, 3), data.AdminId, RolesSistema.Admin));

        Assert.Equal(400, ex.StatusCode);
    }

    private static CreateEventoRequest Request(Seed data, TimeOnly inicio, TimeOnly fin, int personas)
        => new()
        {
            ClienteId = data.ClienteAId,
            AmbienteId = data.Ambiente1Id,
            Personas = personas,
            Fecha = Fecha,
            HoraInicio = inicio,
            HoraFin = fin
        };

    private static UpdateEventoRequest UpdateFrom(CreateEventoRequest request)
        => new()
        {
            ClienteId = request.ClienteId,
            AmbienteId = request.AmbienteId,
            Personas = request.Personas,
            Fecha = request.Fecha,
            HoraInicio = request.HoraInicio,
            HoraFin = request.HoraFin
        };
}
