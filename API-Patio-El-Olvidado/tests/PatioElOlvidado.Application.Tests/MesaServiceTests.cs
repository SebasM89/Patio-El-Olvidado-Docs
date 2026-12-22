using Microsoft.EntityFrameworkCore;
using PatioElOlvidado.Application.Common;
using PatioElOlvidado.Application.DTOs.Mesas;
using PatioElOlvidado.Application.Services;
using PatioElOlvidado.Domain.Entities;
using PatioElOlvidado.Domain.Enums;
using PatioElOlvidado.Infrastructure.Persistence;
using PatioElOlvidado.Infrastructure.Repositories;

namespace PatioElOlvidado.Application.Tests;

public class MesaServiceTests
{
    private static (MesaService Service, AppDbContext Db, int Ambiente1Id, int Ambiente2Id) CreateSut()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        var db = new AppDbContext(options);
        var ambiente1 = new Ambiente { Nombre = "Ambiente 1", CapacidadMaxima = 100 };
        var ambiente2 = new Ambiente { Nombre = "Ambiente 2", CapacidadMaxima = 100 };
        db.Ambientes.AddRange(ambiente1, ambiente2);
        db.SaveChanges();
        db.Mesas.Add(new Mesa { Numero = 1, Capacidad = 2, AmbienteId = ambiente1.Id });
        db.SaveChanges();
        var service = new MesaService(
            new MesaRepository(db),
            new AmbienteRepository(db),
            new UnitOfWork(db));
        return (service, db, ambiente1.Id, ambiente2.Id);
    }

    [Fact]
    public async Task Alta_NumeroNuevo_QuedaEnElCatalogo()
    {
        var (service, db, ambiente1Id, _) = CreateSut();

        var creada = await service.CreateAsync(new CreateMesaRequest
        {
            Numero = 5,
            Capacidad = 8,
            Ubicacion = " Fondo ",
            AmbienteId = ambiente1Id
        });

        Assert.Equal(5, creada.Numero);
        Assert.Equal(8, creada.Capacidad);
        Assert.Equal("Fondo", creada.Ubicacion);
        Assert.Equal(ambiente1Id, creada.AmbienteId);
        Assert.Equal("Ambiente 1", creada.AmbienteNombre);
        Assert.Equal(2, await db.Mesas.CountAsync());
        Assert.Equal(ambiente1Id, (await db.Mesas.SingleAsync(m => m.Numero == 5)).AmbienteId);
    }

    [Fact]
    public async Task Alta_NumeroRepetido_409()
    {
        var (service, _, ambiente1Id, _) = CreateSut();

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            service.CreateAsync(new CreateMesaRequest { Numero = 1, Capacidad = 4, AmbienteId = ambiente1Id }));

        Assert.Equal(409, ex.StatusCode);
    }

    [Fact]
    public async Task Alta_SumaAmbienteMayorA100_400()
    {
        var (service, db, ambiente1Id, _) = CreateSut();
        db.Mesas.Add(new Mesa { Numero = 2, Capacidad = 98, AmbienteId = ambiente1Id });
        await db.SaveChangesAsync();

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            service.CreateAsync(new CreateMesaRequest
            {
                Numero = 9,
                Capacidad = 2,
                AmbienteId = ambiente1Id
            }));

        Assert.Equal(400, ex.StatusCode);
        Assert.Equal("Las mesas de Ambiente 1 no pueden sumar más de 100.", ex.Message);
    }

    [Fact]
    public async Task Listar_AmbienteInexistente_400()
    {
        var (service, _, _, _) = CreateSut();

        var ex = await Assert.ThrowsAsync<AppException>(() => service.ListAsync(999));

        Assert.Equal(400, ex.StatusCode);
    }

    [Fact]
    public async Task Editar_BajarCapacidadConReservaConfirmada_Ok()
    {
        var (service, db, ambiente1Id, _) = CreateSut();
        var mesa = await db.Mesas.SingleAsync();
        await SembrarReservaConfirmadaAsync(db, ambiente1Id);

        var editada = await service.UpdateAsync(mesa.Id, new UpdateMesaRequest
        {
            Numero = 1,
            Capacidad = 1,
            AmbienteId = ambiente1Id
        });

        Assert.Equal(1, editada.Capacidad);
        Assert.Equal(1, (await db.Mesas.SingleAsync()).Capacidad);
    }

    [Fact]
    public async Task Editar_CambiarAmbienteConEventoConfirmado_Ok()
    {
        var (service, db, ambiente1Id, ambiente2Id) = CreateSut();
        var mesa = await db.Mesas.SingleAsync();
        await SembrarEventoConfirmadoAsync(db, ambiente1Id);

        var editada = await service.UpdateAsync(mesa.Id, new UpdateMesaRequest
        {
            Numero = 1,
            Capacidad = 2,
            AmbienteId = ambiente2Id
        });

        Assert.Equal(ambiente2Id, editada.AmbienteId);
        Assert.Equal(ambiente2Id, (await db.Mesas.SingleAsync()).AmbienteId);
    }

    private static async Task SembrarReservaConfirmadaAsync(AppDbContext db, int ambienteId)
    {
        var rol = new Rol { Nombre = "Admin", Descripcion = "Admin" };
        db.Roles.Add(rol);
        await db.SaveChangesAsync();
        var usuario = new Usuario
        {
            Nombre = "Admin",
            Email = "admin@test.local",
            PasswordHash = "x",
            RolId = rol.Id,
            Estado = UsuarioEstado.Activo
        };
        db.Usuarios.Add(usuario);
        var cliente = new Cliente { Nombre = "Ana", Telefono = "111", Activo = true };
        db.Clientes.Add(cliente);
        await db.SaveChangesAsync();
        db.Reservas.Add(new Reserva
        {
            ClienteId = cliente.Id,
            AmbienteId = ambienteId,
            Fecha = new DateOnly(2026, 12, 22),
            HoraInicio = new TimeOnly(20, 0),
            HoraFin = new TimeOnly(21, 0),
            Personas = 2,
            Estado = EstadoReserva.Confirmada,
            CreadoPorUsuarioId = usuario.Id,
            FechaCreacion = DateTime.UtcNow
        });
        await db.SaveChangesAsync();
    }

    private static async Task SembrarEventoConfirmadoAsync(AppDbContext db, int ambienteId)
    {
        var rol = new Rol { Nombre = "Admin", Descripcion = "Admin" };
        db.Roles.Add(rol);
        await db.SaveChangesAsync();
        var usuario = new Usuario
        {
            Nombre = "Admin",
            Email = "admin-evento@test.local",
            PasswordHash = "x",
            RolId = rol.Id,
            Estado = UsuarioEstado.Activo
        };
        db.Usuarios.Add(usuario);
        var cliente = new Cliente { Nombre = "Ana", Telefono = "111", Activo = true };
        db.Clientes.Add(cliente);
        await db.SaveChangesAsync();
        db.Eventos.Add(new Evento
        {
            ClienteId = cliente.Id,
            AmbienteId = ambienteId,
            Fecha = new DateOnly(2026, 12, 22),
            HoraInicio = new TimeOnly(20, 0),
            HoraFin = new TimeOnly(23, 0),
            Personas = 10,
            Estado = EstadoReserva.Confirmada,
            CreadoPorUsuarioId = usuario.Id,
            FechaCreacion = DateTime.UtcNow
        });
        await db.SaveChangesAsync();
    }
}
