using Microsoft.EntityFrameworkCore;
using PatioElOlvidado.Application.Services;
using PatioElOlvidado.Domain.Entities;
using PatioElOlvidado.Domain.Enums;
using PatioElOlvidado.Infrastructure.Persistence;
using PatioElOlvidado.Infrastructure.Repositories;

namespace PatioElOlvidado.Application.Tests;

public class DisponibilidadAmbienteServiceTests
{
  private static async Task<(DisponibilidadAmbienteService Service, AppDbContext Db, Ambiente Ambiente)> CreateSutAsync()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        var db = new AppDbContext(options);

        var rol = new Rol { Nombre = RolesSistema.Admin, Descripcion = "Admin" };
        db.Roles.Add(rol);
        await db.SaveChangesAsync();

        var ambiente = new Ambiente { Nombre = "Ambiente 1", CapacidadMaxima = 100 };
        db.Ambientes.Add(ambiente);
        var usuario = new Usuario
        {
            Nombre = "Admin",
            Email = "admin@test.com",
            PasswordHash = "x",
            RolId = rol.Id
        };
        db.Usuarios.Add(usuario);
        var cliente = new Cliente { Nombre = "Ana", Telefono = "3511111111", Activo = true };
        db.Clientes.Add(cliente);
        await db.SaveChangesAsync();

        var pedidoCobrado = new Pedido
        {
            Tipo = PedidoTipo.Local,
            Estado = PedidoEstado.Cobrado,
            Personas = 2,
            Subtotal = 100,
            Total = 100,
            CreadoPorUsuarioId = usuario.Id
        };
        db.Pedidos.Add(pedidoCobrado);
        await db.SaveChangesAsync();

        db.Reservas.Add(new Reserva
        {
            ClienteId = cliente.Id,
            AmbienteId = ambiente.Id,
            Fecha = new DateOnly(2099, 6, 1),
            HoraInicio = new TimeOnly(20, 0),
            HoraFin = new TimeOnly(21, 30),
            Personas = 80,
            Estado = EstadoReserva.Confirmada,
            PedidoId = pedidoCobrado.Id,
            CreadoPorUsuarioId = usuario.Id
        });
        db.Reservas.Add(new Reserva
        {
            ClienteId = cliente.Id,
            AmbienteId = ambiente.Id,
            Fecha = new DateOnly(2099, 6, 1),
            HoraInicio = new TimeOnly(20, 0),
            HoraFin = new TimeOnly(21, 30),
            Personas = 50,
            Estado = EstadoReserva.Confirmada,
            CreadoPorUsuarioId = usuario.Id
        });
        await db.SaveChangesAsync();

        var service = new DisponibilidadAmbienteService(
            new ReservaRepository(db),
            new EventoRepository(db));

        return (service, db, ambiente);
    }

    [Fact]
    public async Task Consultar_ExcluyeConfirmadaConPedidoCobrado()
    {
        var (service, _, ambiente) = await CreateSutAsync();

        var resultado = await service.ConsultarAsync(
            ambiente,
            personas: 41,
            new DateOnly(2099, 6, 1),
            new TimeOnly(20, 0),
            new TimeOnly(21, 30),
            excluirReservaId: null,
            excluirEventoId: null);

        Assert.Equal(50, resultado.PersonasOcupadas);
        Assert.Equal(50, resultado.CapacidadDisponible);
        Assert.True(resultado.Alcanza);
    }
}