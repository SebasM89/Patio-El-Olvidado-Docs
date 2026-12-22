using Microsoft.EntityFrameworkCore;
using PatioElOlvidado.Application.Common;
using PatioElOlvidado.Application.DTOs.Pedidos;
using PatioElOlvidado.Application.Services;
using PatioElOlvidado.Domain.Entities;
using PatioElOlvidado.Domain.Enums;
using PatioElOlvidado.Infrastructure.Persistence;
using PatioElOlvidado.Infrastructure.Repositories;

namespace PatioElOlvidado.Application.Tests;

public class PedidoServiceTests
{
    private static (PedidoService Service, AppDbContext Db, Producto Activo, Producto Inactivo, Mesa Mesa) CreateSut()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        var db = new AppDbContext(options);

        var activo = new Producto
        {
            Nombre = "Empanada",
            Precio = 1000m,
            Categoria = "Entradas",
            Activo = true
        };
        var inactivo = new Producto
        {
            Nombre = "Plato viejo",
            Precio = 500m,
            Categoria = "Otros",
            Activo = false
        };
        var mesa = new Mesa { Numero = 1, Capacidad = 2, Ubicacion = "Ventana", AmbienteId = 1 };
        db.Productos.AddRange(activo, inactivo);
        db.Mesas.Add(mesa);
        db.SaveChanges();

        var service = new PedidoService(
            new PedidoRepository(db),
            new ProductoRepository(db),
            new ClienteRepository(db),
            new PromocionRepository(db),
            new UnitOfWork(db));
        return (service, db, activo, inactivo, mesa);
    }

    [Fact]
    public async Task Create_CalculatesTotales_WithSnapshotPrecio()
    {
        var (service, _, activo, _, _) = CreateSut();

        var created = await service.CreateAsync(new CreatePedidoRequest
        {
            Tipo = PedidoTipo.Local,
            Personas = 2,
            Detalles =
            [
                new DetallePedidoLineRequest { ProductoId = activo.Id, Cantidad = 2 },
                new DetallePedidoLineRequest { ProductoId = activo.Id, Cantidad = 1 }
            ]
        }, creadoPorUsuarioId: 10);

        Assert.Equal(PedidoEstado.EnPreparacion, created.Estado);
        Assert.Equal(3000m, created.Subtotal);
        Assert.Equal(3000m, created.Total);
        Assert.Equal(2, created.Detalles.Count);
        Assert.All(created.Detalles, d => Assert.Equal(1000m, d.PrecioUnitario));
        Assert.Equal(10, created.CreadoPorUsuarioId);
        Assert.Equal(2, created.Personas);
        Assert.Null(created.MesaId);
        Assert.Null(created.MesaNumero);
    }

    [Fact]
    public async Task Create_ProductoInactivo_Throws400()
    {
        var (service, _, _, inactivo, _) = CreateSut();

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            service.CreateAsync(new CreatePedidoRequest
            {
                Tipo = PedidoTipo.ParaLlevar,
                Detalles = [new DetallePedidoLineRequest { ProductoId = inactivo.Id, Cantidad = 1 }]
            }, creadoPorUsuarioId: 1));

        Assert.Equal(400, ex.StatusCode);
    }

    [Fact]
    public async Task Update_WhenNotEnPreparacion_Throws409_RN04()
    {
        var (service, _, activo, _, mesa) = CreateSut();
        var created = await service.CreateAsync(new CreatePedidoRequest
        {
            Tipo = PedidoTipo.Local,
            Personas = 2,
            Detalles = [new DetallePedidoLineRequest { ProductoId = activo.Id, Cantidad = 1 }]
        }, creadoPorUsuarioId: 1);

        await service.CambiarEstadoAsync(
            created.Id,
            new CambiarEstadoPedidoRequest { Estado = PedidoEstado.Listo },
            usuarioId: 1,
            rol: RolesSistema.Admin);

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            service.UpdateAsync(
                created.Id,
                new UpdatePedidoRequest
                {
                    Tipo = PedidoTipo.ParaLlevar,
                    Detalles = [new DetallePedidoLineRequest { ProductoId = activo.Id, Cantidad = 2 }]
                },
                usuarioId: 1,
                rol: RolesSistema.Admin));

        Assert.Equal(409, ex.StatusCode);
        Assert.Contains("EnPreparacion", ex.Message);
    }

    [Fact]
    public async Task CambiarEstado_Staff_TransitionsOk()
    {
        var (service, _, activo, _, mesa) = CreateSut();
        var created = await service.CreateAsync(new CreatePedidoRequest
        {
            Tipo = PedidoTipo.Local,
            Personas = 2,
            Detalles = [new DetallePedidoLineRequest { ProductoId = activo.Id, Cantidad = 1 }]
        }, creadoPorUsuarioId: 1);

        var listo = await service.CambiarEstadoAsync(
            created.Id,
            new CambiarEstadoPedidoRequest { Estado = PedidoEstado.Listo },
            1,
            RolesSistema.Empleado);
        Assert.Equal(PedidoEstado.Listo, listo.Estado);

        var entregado = await service.CambiarEstadoAsync(
            created.Id,
            new CambiarEstadoPedidoRequest { Estado = PedidoEstado.Entregado },
            1,
            RolesSistema.Empleado);
        Assert.Equal(PedidoEstado.Entregado, entregado.Estado);

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            service.CambiarEstadoAsync(
                created.Id,
                new CambiarEstadoPedidoRequest { Estado = PedidoEstado.Cancelado },
                1,
                RolesSistema.Admin));
        Assert.Equal(409, ex.StatusCode);
    }

    [Fact]
    public async Task Cliente_CannotMarkListo_AndOnlySeesOwn()
    {
        var (service, _, activo, _, mesa) = CreateSut();
        var propio = await service.CreateAsync(new CreatePedidoRequest
        {
            Tipo = PedidoTipo.ParaLlevar,
            Detalles = [new DetallePedidoLineRequest { ProductoId = activo.Id, Cantidad = 1 }]
        }, creadoPorUsuarioId: 20);

        await service.CreateAsync(new CreatePedidoRequest
        {
            Tipo = PedidoTipo.Local,
            Personas = 2,
            Detalles = [new DetallePedidoLineRequest { ProductoId = activo.Id, Cantidad = 1 }]
        }, creadoPorUsuarioId: 99);

        var list = await service.ListAsync(new PedidoFilterQuery(), usuarioId: 20, rol: RolesSistema.Cliente);
        Assert.Single(list);
        Assert.Equal(propio.Id, list[0].Id);

        var allStaff = await service.ListAsync(new PedidoFilterQuery(), 1, RolesSistema.Admin);
        var notOwn = allStaff.First(p => p.CreadoPorUsuarioId != 20);
        Assert.Null(await service.GetByIdAsync(notOwn.Id, 20, RolesSistema.Cliente));

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            service.CambiarEstadoAsync(
                propio.Id,
                new CambiarEstadoPedidoRequest { Estado = PedidoEstado.Listo },
                20,
                RolesSistema.Cliente));
        Assert.Equal(403, ex.StatusCode);

        var cancelado = await service.CambiarEstadoAsync(
            propio.Id,
            new CambiarEstadoPedidoRequest { Estado = PedidoEstado.Cancelado },
            20,
            RolesSistema.Cliente);
        Assert.Equal(PedidoEstado.Cancelado, cancelado.Estado);
    }

    [Fact]
    public async Task Update_Cliente_Throws403()
    {
        var (service, _, activo, _, _) = CreateSut();
        var created = await service.CreateAsync(new CreatePedidoRequest
        {
            Tipo = PedidoTipo.ParaLlevar,
            Detalles = [new DetallePedidoLineRequest { ProductoId = activo.Id, Cantidad = 1 }]
        }, creadoPorUsuarioId: 20);

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            service.UpdateAsync(
                created.Id,
                new UpdatePedidoRequest
                {
                    Tipo = PedidoTipo.ParaLlevar,
                    Detalles = [new DetallePedidoLineRequest { ProductoId = activo.Id, Cantidad = 2 }]
                },
                20,
                RolesSistema.Cliente));

        Assert.Equal(403, ex.StatusCode);
    }

    [Fact]
    public async Task Update_EnPreparacion_RecalculatesTotales()
    {
        var (service, _, activo, _, mesa) = CreateSut();
        var created = await service.CreateAsync(new CreatePedidoRequest
        {
            Tipo = PedidoTipo.Local,
            Personas = 2,
            Detalles = [new DetallePedidoLineRequest { ProductoId = activo.Id, Cantidad = 1 }]
        }, creadoPorUsuarioId: 5);

        var updated = await service.UpdateAsync(
            created.Id,
            new UpdatePedidoRequest
            {
                Tipo = PedidoTipo.ParaLlevar,
                Detalles = [new DetallePedidoLineRequest { ProductoId = activo.Id, Cantidad = 3 }]
            },
            5,
            RolesSistema.Admin);

        Assert.Equal(PedidoTipo.ParaLlevar, updated.Tipo);
        Assert.Equal(3000m, updated.Total);
        Assert.Single(updated.Detalles);
        Assert.Equal(3, updated.Detalles[0].Cantidad);
        Assert.Null(updated.MesaId);
        Assert.Null(updated.MesaNumero);
        Assert.Null(updated.Personas);
    }

    [Fact]
    public async Task Create_ClienteVisitas4_AplicaDescuento10_RN05()
    {
        var (service, db, activo, _, mesa) = CreateSut();
        var cliente = new Cliente
        {
            Nombre = "Fiel",
            Telefono = "123",
            Visitas = 4,
            Activo = true
        };
        db.Clientes.Add(cliente);
        await db.SaveChangesAsync();

        var created = await service.CreateAsync(new CreatePedidoRequest
        {
            Tipo = PedidoTipo.Local,
            Personas = 2,
            ClienteId = cliente.Id,
            Detalles = [new DetallePedidoLineRequest { ProductoId = activo.Id, Cantidad = 2 }]
        }, creadoPorUsuarioId: 1);

        Assert.Equal(2000m, created.Subtotal);
        Assert.Equal(1800m, created.Total);
        Assert.Equal(200m, created.DescuentoMonto);
        Assert.True(created.DescuentoAplicado);
    }

    [Fact]
    public async Task Create_ClienteVisitas3_SinDescuento_RN05()
    {
        var (service, db, activo, _, mesa) = CreateSut();
        var cliente = new Cliente
        {
            Nombre = "Casi",
            Telefono = "456",
            Visitas = 3,
            Activo = true
        };
        db.Clientes.Add(cliente);
        await db.SaveChangesAsync();

        var created = await service.CreateAsync(new CreatePedidoRequest
        {
            Tipo = PedidoTipo.Local,
            Personas = 2,
            ClienteId = cliente.Id,
            Detalles = [new DetallePedidoLineRequest { ProductoId = activo.Id, Cantidad = 2 }]
        }, creadoPorUsuarioId: 1);

        Assert.Equal(2000m, created.Subtotal);
        Assert.Equal(2000m, created.Total);
        Assert.Equal(0m, created.DescuentoMonto);
        Assert.False(created.DescuentoAplicado);
    }

    [Fact]
    public async Task Create_ClienteIdInexistente_Throws400()
    {
        var (service, _, activo, _, mesa) = CreateSut();

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            service.CreateAsync(new CreatePedidoRequest
            {
                Tipo = PedidoTipo.Local,
                Personas = 2,
                ClienteId = 9999,
                Detalles = [new DetallePedidoLineRequest { ProductoId = activo.Id, Cantidad = 1 }]
            }, creadoPorUsuarioId: 1));

        Assert.Equal(400, ex.StatusCode);
    }

    [Fact]
    public async Task Create_ClienteInactivo_Throws400()
    {
        var (service, db, activo, _, mesa) = CreateSut();
        var cliente = new Cliente
        {
            Nombre = "Baja",
            Telefono = "789",
            Visitas = 0,
            Activo = false
        };
        db.Clientes.Add(cliente);
        await db.SaveChangesAsync();

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            service.CreateAsync(new CreatePedidoRequest
            {
                Tipo = PedidoTipo.Local,
                Personas = 2,
                ClienteId = cliente.Id,
                Detalles = [new DetallePedidoLineRequest { ProductoId = activo.Id, Cantidad = 1 }]
            }, creadoPorUsuarioId: 1));

        Assert.Equal(400, ex.StatusCode);
    }

    [Fact]
    public async Task List_Staff_FilterClienteId_ReturnsOnlyThatClient()
    {
        var (service, db, activo, _, mesa) = CreateSut();
        var clienteA = await AddClienteAsync(db, "Cliente A", "111", visitas: 0);
        var clienteB = await AddClienteAsync(db, "Cliente B", "222", visitas: 1);

        var pedidoA = await service.CreateAsync(new CreatePedidoRequest
        {
            Tipo = PedidoTipo.Local,
            Personas = 2,
            ClienteId = clienteA.Id,
            Detalles = [new DetallePedidoLineRequest { ProductoId = activo.Id, Cantidad = 1 }]
        }, creadoPorUsuarioId: 1);
        await service.CreateAsync(new CreatePedidoRequest
        {
            Tipo = PedidoTipo.ParaLlevar,
            ClienteId = clienteB.Id,
            Detalles = [new DetallePedidoLineRequest { ProductoId = activo.Id, Cantidad = 1 }]
        }, creadoPorUsuarioId: 1);
        await service.CreateAsync(new CreatePedidoRequest
        {
            Tipo = PedidoTipo.Local,
            Personas = 2,
            Detalles = [new DetallePedidoLineRequest { ProductoId = activo.Id, Cantidad = 1 }]
        }, creadoPorUsuarioId: 1);

        var list = await service.ListAsync(
            new PedidoFilterQuery { ClienteId = clienteA.Id },
            usuarioId: 1,
            rol: RolesSistema.Admin);

        Assert.Single(list);
        Assert.Equal(pedidoA.Id, list[0].Id);
        Assert.Equal(clienteA.Id, list[0].ClienteId);
    }

    [Fact]
    public async Task List_Staff_ClienteIdOmitido_ReturnsAll()
    {
        var (service, db, activo, _, mesa) = CreateSut();
        var cliente = await AddClienteAsync(db, "Con ficha", "333", visitas: 0);
        await service.CreateAsync(new CreatePedidoRequest
        {
            Tipo = PedidoTipo.Local,
            Personas = 2,
            ClienteId = cliente.Id,
            Detalles = [new DetallePedidoLineRequest { ProductoId = activo.Id, Cantidad = 1 }]
        }, creadoPorUsuarioId: 1);
        await service.CreateAsync(new CreatePedidoRequest
        {
            Tipo = PedidoTipo.Local,
            Personas = 2,
            Detalles = [new DetallePedidoLineRequest { ProductoId = activo.Id, Cantidad = 1 }]
        }, creadoPorUsuarioId: 1);

        var list = await service.ListAsync(new PedidoFilterQuery(), 1, RolesSistema.Empleado);
        Assert.Equal(2, list.Count);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task List_Staff_ClienteIdNoPositivo_Throws400(int clienteId)
    {
        var (service, _, _, _, _) = CreateSut();

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            service.ListAsync(new PedidoFilterQuery { ClienteId = clienteId }, 1, RolesSistema.Admin));

        Assert.Equal(400, ex.StatusCode);
    }

    [Fact]
    public async Task List_Staff_ClienteIdInexistente_Throws400()
    {
        var (service, _, _, _, _) = CreateSut();

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            service.ListAsync(new PedidoFilterQuery { ClienteId = 99999 }, 1, RolesSistema.Admin));

        Assert.Equal(400, ex.StatusCode);
    }

    [Fact]
    public async Task List_Staff_ClienteExistenteSinPedidos_ReturnsEmpty()
    {
        var (service, db, activo, _, mesa) = CreateSut();
        var conPedido = await AddClienteAsync(db, "Con pedido", "444", visitas: 0);
        var sinPedido = await AddClienteAsync(db, "Sin pedido", "555", visitas: 0);
        await service.CreateAsync(new CreatePedidoRequest
        {
            Tipo = PedidoTipo.Local,
            Personas = 2,
            ClienteId = conPedido.Id,
            Detalles = [new DetallePedidoLineRequest { ProductoId = activo.Id, Cantidad = 1 }]
        }, creadoPorUsuarioId: 1);

        var list = await service.ListAsync(
            new PedidoFilterQuery { ClienteId = sinPedido.Id },
            1,
            RolesSistema.Admin);

        Assert.Empty(list);
    }

    [Fact]
    public async Task List_Staff_ClienteInactivo_AllowsFilter()
    {
        var (service, db, activo, _, mesa) = CreateSut();
        var cliente = await AddClienteAsync(db, "Baja", "666", visitas: 2, activo: true);
        var pedido = await service.CreateAsync(new CreatePedidoRequest
        {
            Tipo = PedidoTipo.Local,
            Personas = 2,
            ClienteId = cliente.Id,
            Detalles = [new DetallePedidoLineRequest { ProductoId = activo.Id, Cantidad = 1 }]
        }, creadoPorUsuarioId: 1);

        cliente.Activo = false;
        await db.SaveChangesAsync();

        var list = await service.ListAsync(
            new PedidoFilterQuery { ClienteId = cliente.Id },
            1,
            RolesSistema.Admin);

        Assert.Single(list);
        Assert.Equal(pedido.Id, list[0].Id);
    }

    [Fact]
    public async Task List_Staff_CombinesClienteIdWithEstadoAndTipo()
    {
        var (service, db, activo, _, mesa) = CreateSut();
        var cliente = await AddClienteAsync(db, "Combo", "777", visitas: 0);

        var localPrep = await service.CreateAsync(new CreatePedidoRequest
        {
            Tipo = PedidoTipo.Local,
            Personas = 2,
            ClienteId = cliente.Id,
            Detalles = [new DetallePedidoLineRequest { ProductoId = activo.Id, Cantidad = 1 }]
        }, creadoPorUsuarioId: 1);
        var llevar = await service.CreateAsync(new CreatePedidoRequest
        {
            Tipo = PedidoTipo.ParaLlevar,
            ClienteId = cliente.Id,
            Detalles = [new DetallePedidoLineRequest { ProductoId = activo.Id, Cantidad = 1 }]
        }, creadoPorUsuarioId: 1);
        await service.CambiarEstadoAsync(
            llevar.Id,
            new CambiarEstadoPedidoRequest { Estado = PedidoEstado.Listo },
            1,
            RolesSistema.Admin);
        await service.CreateAsync(new CreatePedidoRequest
        {
            Tipo = PedidoTipo.ParaLlevar,
            Detalles = [new DetallePedidoLineRequest { ProductoId = activo.Id, Cantidad = 1 }]
        }, creadoPorUsuarioId: 1);

        var list = await service.ListAsync(
            new PedidoFilterQuery
            {
                ClienteId = cliente.Id,
                Tipo = PedidoTipo.ParaLlevar,
                Estado = PedidoEstado.Listo
            },
            1,
            RolesSistema.Admin);

        Assert.Single(list);
        Assert.Equal(llevar.Id, list[0].Id);
        Assert.DoesNotContain(list, p => p.Id == localPrep.Id);
    }

    [Fact]
    public async Task List_Cliente_IgnoresClienteId_AndKeepsOwnScope()
    {
        var (service, db, activo, _, mesa) = CreateSut();
        var clienteA = await AddClienteAsync(db, "A", "888", visitas: 0);
        var clienteB = await AddClienteAsync(db, "B", "999", visitas: 0);

        var propio = await service.CreateAsync(new CreatePedidoRequest
        {
            Tipo = PedidoTipo.Local,
            Personas = 2,
            ClienteId = clienteA.Id,
            Detalles = [new DetallePedidoLineRequest { ProductoId = activo.Id, Cantidad = 1 }]
        }, creadoPorUsuarioId: 20);
        await service.CreateAsync(new CreatePedidoRequest
        {
            Tipo = PedidoTipo.ParaLlevar,
            ClienteId = clienteB.Id,
            Detalles = [new DetallePedidoLineRequest { ProductoId = activo.Id, Cantidad = 1 }]
        }, creadoPorUsuarioId: 99);

        var list = await service.ListAsync(
            new PedidoFilterQuery { ClienteId = clienteB.Id },
            usuarioId: 20,
            rol: RolesSistema.Cliente);

        Assert.Single(list);
        Assert.Equal(propio.Id, list[0].Id);

        var invalidIgnored = await service.ListAsync(
            new PedidoFilterQuery { ClienteId = 0 },
            usuarioId: 20,
            rol: RolesSistema.Cliente);
        Assert.Single(invalidIgnored);
        Assert.Equal(propio.Id, invalidIgnored[0].Id);
    }

    [Fact]
    public async Task GetById_AndList_SinPagos_MontoCobradoCero_SaldoIgualTotal()
    {
        var (service, _, activo, _, mesa) = CreateSut();
        var created = await service.CreateAsync(new CreatePedidoRequest
        {
            Tipo = PedidoTipo.Local,
            Personas = 2,
            Detalles = [new DetallePedidoLineRequest { ProductoId = activo.Id, Cantidad = 2 }]
        }, creadoPorUsuarioId: 1);

        Assert.Equal(0m, created.MontoCobrado);
        Assert.Equal(created.Total, created.Saldo);

        var detail = await service.GetByIdAsync(created.Id, 1, RolesSistema.Admin);
        Assert.NotNull(detail);
        Assert.Equal(0m, detail!.MontoCobrado);
        Assert.Equal(2000m, detail.Saldo);

        var list = await service.ListAsync(new PedidoFilterQuery(), 1, RolesSistema.Admin);
        var listed = Assert.Single(list);
        Assert.Equal(0m, listed.MontoCobrado);
        Assert.Equal(2000m, listed.Saldo);
    }

    [Fact]
    public async Task GetById_AndList_PagoParcial_SaldoRestante()
    {
        var (service, db, activo, _, mesa) = CreateSut();
        var created = await service.CreateAsync(new CreatePedidoRequest
        {
            Tipo = PedidoTipo.Local,
            Personas = 2,
            Detalles = [new DetallePedidoLineRequest { ProductoId = activo.Id, Cantidad = 2 }]
        }, creadoPorUsuarioId: 1);
        await AddPagoAsync(db, created.Id, 800m, PagoEstado.Completado);

        var detail = await service.GetByIdAsync(created.Id, 1, RolesSistema.Admin);
        Assert.NotNull(detail);
        Assert.Equal(800m, detail!.MontoCobrado);
        Assert.Equal(1200m, detail.Saldo);

        var listed = Assert.Single(await service.ListAsync(new PedidoFilterQuery(), 1, RolesSistema.Admin));
        Assert.Equal(800m, listed.MontoCobrado);
        Assert.Equal(1200m, listed.Saldo);
    }

    [Fact]
    public async Task GetById_AndList_PagoTotal_SaldoCero()
    {
        var (service, db, activo, _, mesa) = CreateSut();
        var created = await service.CreateAsync(new CreatePedidoRequest
        {
            Tipo = PedidoTipo.Local,
            Personas = 2,
            Detalles = [new DetallePedidoLineRequest { ProductoId = activo.Id, Cantidad = 2 }]
        }, creadoPorUsuarioId: 1);
        await AddPagoAsync(db, created.Id, 2000m, PagoEstado.Completado);

        var detail = await service.GetByIdAsync(created.Id, 1, RolesSistema.Admin);
        Assert.NotNull(detail);
        Assert.Equal(2000m, detail!.MontoCobrado);
        Assert.Equal(0m, detail.Saldo);

        var listed = Assert.Single(await service.ListAsync(new PedidoFilterQuery(), 1, RolesSistema.Admin));
        Assert.Equal(2000m, listed.MontoCobrado);
        Assert.Equal(0m, listed.Saldo);
    }

    [Fact]
    public async Task GetById_AndList_PagoAnulado_NoSuma()
    {
        var (service, db, activo, _, mesa) = CreateSut();
        var created = await service.CreateAsync(new CreatePedidoRequest
        {
            Tipo = PedidoTipo.Local,
            Personas = 2,
            Detalles = [new DetallePedidoLineRequest { ProductoId = activo.Id, Cantidad = 2 }]
        }, creadoPorUsuarioId: 1);
        await AddPagoAsync(db, created.Id, 2000m, PagoEstado.Anulado);
        await AddPagoAsync(db, created.Id, 500m, PagoEstado.Completado);

        var detail = await service.GetByIdAsync(created.Id, 1, RolesSistema.Admin);
        Assert.NotNull(detail);
        Assert.Equal(500m, detail!.MontoCobrado);
        Assert.Equal(1500m, detail.Saldo);

        var listed = Assert.Single(await service.ListAsync(new PedidoFilterQuery(), 1, RolesSistema.Admin));
        Assert.Equal(500m, listed.MontoCobrado);
        Assert.Equal(1500m, listed.Saldo);
    }

    [Fact]
    public async Task CambiarEstado_DesdeCobrado_Throws409_RN17()
    {
        var (service, db, activo, _, mesa) = CreateSut();
        var created = await service.CreateAsync(new CreatePedidoRequest
        {
            Tipo = PedidoTipo.Local,
            Personas = 2,
            Detalles = [new DetallePedidoLineRequest { ProductoId = activo.Id, Cantidad = 1 }]
        }, creadoPorUsuarioId: 1);
        await service.CambiarEstadoAsync(
            created.Id,
            new CambiarEstadoPedidoRequest { Estado = PedidoEstado.Listo },
            1,
            RolesSistema.Admin);

        var pedido = await db.Pedidos.FirstAsync(p => p.Id == created.Id);
        pedido.EstadoAntesDeCobrado = PedidoEstado.Listo;
        pedido.Estado = PedidoEstado.Cobrado;
        await db.SaveChangesAsync();

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            service.CambiarEstadoAsync(
                created.Id,
                new CambiarEstadoPedidoRequest { Estado = PedidoEstado.Entregado },
                1,
                RolesSistema.Admin));
        Assert.Equal(409, ex.StatusCode);
    }

    [Fact]
    public async Task Update_PedidoCobrado_Throws409_RN04()
    {
        var (service, db, activo, _, mesa) = CreateSut();
        var created = await service.CreateAsync(new CreatePedidoRequest
        {
            Tipo = PedidoTipo.Local,
            Personas = 2,
            Detalles = [new DetallePedidoLineRequest { ProductoId = activo.Id, Cantidad = 1 }]
        }, creadoPorUsuarioId: 1);
        await service.CambiarEstadoAsync(
            created.Id,
            new CambiarEstadoPedidoRequest { Estado = PedidoEstado.Listo },
            1,
            RolesSistema.Admin);

        var pedido = await db.Pedidos.FirstAsync(p => p.Id == created.Id);
        pedido.EstadoAntesDeCobrado = PedidoEstado.Listo;
        pedido.Estado = PedidoEstado.Cobrado;
        await db.SaveChangesAsync();

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            service.UpdateAsync(
                created.Id,
                new UpdatePedidoRequest
                {
                    Tipo = PedidoTipo.ParaLlevar,
                    Detalles = [new DetallePedidoLineRequest { ProductoId = activo.Id, Cantidad = 2 }]
                },
                1,
                RolesSistema.Admin));
        Assert.Equal(409, ex.StatusCode);
    }

    [Fact]
    public async Task List_FilterEstadoCobrado_ReturnsOnlyCobrado()
    {
        var (service, db, activo, _, mesa) = CreateSut();
        var cobrado = await service.CreateAsync(new CreatePedidoRequest
        {
            Tipo = PedidoTipo.Local,
            Personas = 2,
            Detalles = [new DetallePedidoLineRequest { ProductoId = activo.Id, Cantidad = 1 }]
        }, creadoPorUsuarioId: 1);
        await service.CambiarEstadoAsync(
            cobrado.Id,
            new CambiarEstadoPedidoRequest { Estado = PedidoEstado.Listo },
            1,
            RolesSistema.Admin);
        var entity = await db.Pedidos.FirstAsync(p => p.Id == cobrado.Id);
        entity.EstadoAntesDeCobrado = PedidoEstado.Listo;
        entity.Estado = PedidoEstado.Cobrado;
        await db.SaveChangesAsync();

        await service.CreateAsync(new CreatePedidoRequest
        {
            Tipo = PedidoTipo.Local,
            Personas = 2,
            Detalles = [new DetallePedidoLineRequest { ProductoId = activo.Id, Cantidad = 1 }]
        }, creadoPorUsuarioId: 1);

        var list = await service.ListAsync(
            new PedidoFilterQuery { Estado = PedidoEstado.Cobrado },
            1,
            RolesSistema.Admin);

        Assert.Single(list);
        Assert.Equal(cobrado.Id, list[0].Id);
        Assert.Equal(PedidoEstado.Cobrado, list[0].Estado);
    }

    [Fact]
    public async Task Create_LocalSinPersonas_Throws400_RN19()
    {
        var (service, _, activo, _, _) = CreateSut();

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            service.CreateAsync(new CreatePedidoRequest
            {
                Tipo = PedidoTipo.Local,
                Detalles = [new DetallePedidoLineRequest { ProductoId = activo.Id, Cantidad = 1 }]
            }, creadoPorUsuarioId: 1));

        Assert.Equal(400, ex.StatusCode);
        Assert.Equal("El pedido Local requiere la cantidad de personas.", ex.Message);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(101)]
    public async Task Create_LocalPersonasFueraDeRango_Throws400_RN19(int personas)
    {
        var (service, _, activo, _, _) = CreateSut();

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            service.CreateAsync(new CreatePedidoRequest
            {
                Tipo = PedidoTipo.Local,
                Personas = personas,
                Detalles = [new DetallePedidoLineRequest { ProductoId = activo.Id, Cantidad = 1 }]
            }, creadoPorUsuarioId: 1));

        Assert.Equal(400, ex.StatusCode);
        Assert.Equal("Personas debe estar entre 1 y 100.", ex.Message);
    }

    [Fact]
    public async Task Create_Local_IgnoraMesaId_PersisteMesaNull_RN19()
    {
        var (service, db, activo, _, mesa) = CreateSut();

        var created = await service.CreateAsync(new CreatePedidoRequest
        {
            Tipo = PedidoTipo.Local,
            MesaId = mesa.Id,
            Personas = 3,
            Detalles = [new DetallePedidoLineRequest { ProductoId = activo.Id, Cantidad = 1 }]
        }, creadoPorUsuarioId: 1);

        Assert.Equal(3, created.Personas);
        Assert.Null(created.MesaId);
        Assert.Null(created.MesaNumero);
        var entity = await db.Pedidos.SingleAsync(p => p.Id == created.Id);
        Assert.Null(entity.MesaId);
        Assert.Equal(3, entity.Personas);
    }

    [Fact]
    public async Task Create_ParaLlevar_IgnoraPersonasYMesa_PersisteNull_RN19()
    {
        var (service, db, activo, _, mesa) = CreateSut();

        var created = await service.CreateAsync(new CreatePedidoRequest
        {
            Tipo = PedidoTipo.ParaLlevar,
            MesaId = mesa.Id,
            Personas = 4,
            Detalles = [new DetallePedidoLineRequest { ProductoId = activo.Id, Cantidad = 1 }]
        }, creadoPorUsuarioId: 1);

        Assert.Null(created.Personas);
        Assert.Null(created.MesaId);
        Assert.Null(created.MesaNumero);
        var entity = await db.Pedidos.SingleAsync(p => p.Id == created.Id);
        Assert.Null(entity.Personas);
        Assert.Null(entity.MesaId);
    }

    [Fact]
    public async Task Create_DosLocal_NoOcupanCupo_RN19()
    {
        var (service, _, activo, _, _) = CreateSut();

        var a = await service.CreateAsync(new CreatePedidoRequest
        {
            Tipo = PedidoTipo.Local,
            Personas = 2,
            Detalles = [new DetallePedidoLineRequest { ProductoId = activo.Id, Cantidad = 1 }]
        }, creadoPorUsuarioId: 1);
        var b = await service.CreateAsync(new CreatePedidoRequest
        {
            Tipo = PedidoTipo.Local,
            Personas = 4,
            Detalles = [new DetallePedidoLineRequest { ProductoId = activo.Id, Cantidad = 2 }]
        }, creadoPorUsuarioId: 1);

        Assert.Equal(2, a.Personas);
        Assert.Equal(4, b.Personas);
        Assert.Null(a.MesaId);
        Assert.Null(b.MesaId);
    }

    [Fact]
    public async Task Update_LocalSinPersonas_Throws400_RN19()
    {
        var (service, _, activo, _, _) = CreateSut();
        var created = await service.CreateAsync(new CreatePedidoRequest
        {
            Tipo = PedidoTipo.Local,
            Personas = 2,
            Detalles = [new DetallePedidoLineRequest { ProductoId = activo.Id, Cantidad = 1 }]
        }, creadoPorUsuarioId: 1);

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            service.UpdateAsync(
                created.Id,
                new UpdatePedidoRequest
                {
                    Tipo = PedidoTipo.Local,
                    Detalles = [new DetallePedidoLineRequest { ProductoId = activo.Id, Cantidad = 2 }]
                },
                1,
                RolesSistema.Admin));

        Assert.Equal(400, ex.StatusCode);
        Assert.Equal("El pedido Local requiere la cantidad de personas.", ex.Message);
    }

    [Fact]
    public async Task Update_ParaLlevarALocal_ExigePersonas_RN19()
    {
        var (service, _, activo, _, _) = CreateSut();
        var created = await service.CreateAsync(new CreatePedidoRequest
        {
            Tipo = PedidoTipo.ParaLlevar,
            Detalles = [new DetallePedidoLineRequest { ProductoId = activo.Id, Cantidad = 1 }]
        }, creadoPorUsuarioId: 1);

        var sinPersonas = await Assert.ThrowsAsync<AppException>(() =>
            service.UpdateAsync(
                created.Id,
                new UpdatePedidoRequest
                {
                    Tipo = PedidoTipo.Local,
                    Detalles = [new DetallePedidoLineRequest { ProductoId = activo.Id, Cantidad = 1 }]
                },
                1,
                RolesSistema.Admin));
        Assert.Equal(400, sinPersonas.StatusCode);
        Assert.Equal("El pedido Local requiere la cantidad de personas.", sinPersonas.Message);

        var updated = await service.UpdateAsync(
            created.Id,
            new UpdatePedidoRequest
            {
                Tipo = PedidoTipo.Local,
                Personas = 2,
                Detalles = [new DetallePedidoLineRequest { ProductoId = activo.Id, Cantidad = 1 }]
            },
            1,
            RolesSistema.Admin);

        Assert.Equal(PedidoTipo.Local, updated.Tipo);
        Assert.Equal(2, updated.Personas);
        Assert.Null(updated.MesaId);
        Assert.Null(updated.MesaNumero);
    }

    [Fact]
    public async Task Update_LocalAParaLlevar_LimpiaPersonasAunqueBodyLasTraiga_RN19()
    {
        var (service, db, activo, _, mesa) = CreateSut();
        var created = await service.CreateAsync(new CreatePedidoRequest
        {
            Tipo = PedidoTipo.Local,
            Personas = 2,
            Detalles = [new DetallePedidoLineRequest { ProductoId = activo.Id, Cantidad = 1 }]
        }, creadoPorUsuarioId: 1);

        var updated = await service.UpdateAsync(
            created.Id,
            new UpdatePedidoRequest
            {
                Tipo = PedidoTipo.ParaLlevar,
                MesaId = mesa.Id,
                Personas = 5,
                Detalles = [new DetallePedidoLineRequest { ProductoId = activo.Id, Cantidad = 1 }]
            },
            1,
            RolesSistema.Admin);

        Assert.Equal(PedidoTipo.ParaLlevar, updated.Tipo);
        Assert.Null(updated.Personas);
        Assert.Null(updated.MesaId);
        Assert.Null(updated.MesaNumero);
        var entity = await db.Pedidos.SingleAsync(p => p.Id == created.Id);
        Assert.Null(entity.Personas);
        Assert.Null(entity.MesaId);
    }

    [Fact]
    public async Task Update_LocalLegadoSinPersonas_ExigeCompletar_RN19()
    {
        var (service, db, activo, _, mesa) = CreateSut();
        var pedido = new Pedido
        {
            Tipo = PedidoTipo.Local,
            Estado = PedidoEstado.EnPreparacion,
            Subtotal = 1000m,
            Total = 1000m,
            MesaId = mesa.Id,
            Personas = null,
            CreadoPorUsuarioId = 1,
            FechaCreacion = DateTime.UtcNow,
            Detalles =
            [
                new DetallePedido
                {
                    ProductoId = activo.Id,
                    Cantidad = 1,
                    PrecioUnitario = 1000m
                }
            ]
        };
        db.Pedidos.Add(pedido);
        await db.SaveChangesAsync();

        var sinPersonas = await Assert.ThrowsAsync<AppException>(() =>
            service.UpdateAsync(
                pedido.Id,
                new UpdatePedidoRequest
                {
                    Tipo = PedidoTipo.Local,
                    Detalles = [new DetallePedidoLineRequest { ProductoId = activo.Id, Cantidad = 1 }]
                },
                1,
                RolesSistema.Admin));
        Assert.Equal(400, sinPersonas.StatusCode);

        var updated = await service.UpdateAsync(
            pedido.Id,
            new UpdatePedidoRequest
            {
                Tipo = PedidoTipo.Local,
                MesaId = mesa.Id,
                Personas = 6,
                Detalles = [new DetallePedidoLineRequest { ProductoId = activo.Id, Cantidad = 1 }]
            },
            1,
            RolesSistema.Admin);

        Assert.Equal(6, updated.Personas);
        Assert.Null(updated.MesaId);
        var entity = await db.Pedidos.SingleAsync(p => p.Id == pedido.Id);
        Assert.Null(entity.MesaId);
        Assert.Equal(6, entity.Personas);
    }

    [Fact]
    public async Task GetById_LocalLegadoSinPersonas_PersonasNull_RN19()
    {
        var (service, db, activo, _, mesa) = CreateSut();
        var pedido = new Pedido
        {
            Tipo = PedidoTipo.Local,
            Estado = PedidoEstado.EnPreparacion,
            Subtotal = 1000m,
            Total = 1000m,
            MesaId = mesa.Id,
            Personas = null,
            CreadoPorUsuarioId = 1,
            FechaCreacion = DateTime.UtcNow,
            Detalles =
            [
                new DetallePedido
                {
                    ProductoId = activo.Id,
                    Cantidad = 1,
                    PrecioUnitario = 1000m
                }
            ]
        };
        db.Pedidos.Add(pedido);
        await db.SaveChangesAsync();

        var dto = await service.GetByIdAsync(pedido.Id, 1, RolesSistema.Admin);
        Assert.NotNull(dto);
        Assert.Null(dto!.Personas);
        Assert.Equal(mesa.Id, dto.MesaId);
        Assert.Equal(mesa.Numero, dto.MesaNumero);

        var listed = Assert.Single(await service.ListAsync(new PedidoFilterQuery(), 1, RolesSistema.Admin));
        Assert.Null(listed.Personas);
        Assert.Equal(mesa.Id, listed.MesaId);
        Assert.Equal(mesa.Numero, listed.MesaNumero);
    }

    [Fact]
    public async Task List_FilterProductoId_ReturnsPedidosWithThatLine_KeepsOtherLines()
    {
        var (service, db, activo, _, mesa) = CreateSut();
        var otro = new Producto
        {
            Nombre = "Limonada",
            Precio = 800m,
            Categoria = "Bebidas",
            Activo = true
        };
        db.Productos.Add(otro);
        await db.SaveChangesAsync();

        var mixto = await service.CreateAsync(new CreatePedidoRequest
        {
            Tipo = PedidoTipo.Local,
            Personas = 2,
            Detalles =
            [
                new DetallePedidoLineRequest { ProductoId = activo.Id, Cantidad = 1 },
                new DetallePedidoLineRequest { ProductoId = otro.Id, Cantidad = 2 }
            ]
        }, creadoPorUsuarioId: 1);
        await service.CreateAsync(new CreatePedidoRequest
        {
            Tipo = PedidoTipo.ParaLlevar,
            Detalles = [new DetallePedidoLineRequest { ProductoId = otro.Id, Cantidad = 1 }]
        }, creadoPorUsuarioId: 1);

        var list = await service.ListAsync(
            new PedidoFilterQuery { ProductoId = activo.Id },
            1,
            RolesSistema.Admin);

        var found = Assert.Single(list);
        Assert.Equal(mixto.Id, found.Id);
        Assert.Equal(2, found.Detalles.Count);
        Assert.Contains(found.Detalles, d => d.ProductoId == activo.Id);
        Assert.Contains(found.Detalles, d => d.ProductoId == otro.Id);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-3)]
    public async Task List_ProductoIdNoPositivo_Throws400(int productoId)
    {
        var (service, _, _, _, _) = CreateSut();

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            service.ListAsync(new PedidoFilterQuery { ProductoId = productoId }, 1, RolesSistema.Admin));

        Assert.Equal(400, ex.StatusCode);
        Assert.Equal("productoId debe ser mayor a cero.", ex.Message);
    }

    [Fact]
    public async Task List_ProductoIdInexistente_Throws400()
    {
        var (service, _, _, _, _) = CreateSut();

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            service.ListAsync(new PedidoFilterQuery { ProductoId = 99999 }, 1, RolesSistema.Admin));

        Assert.Equal(400, ex.StatusCode);
        Assert.Equal("Producto 99999 no encontrado.", ex.Message);
    }

    [Fact]
    public async Task List_ProductoInactivoExistente_Returns200()
    {
        var (service, db, activo, inactivo, mesa) = CreateSut();
        var pedido = await service.CreateAsync(new CreatePedidoRequest
        {
            Tipo = PedidoTipo.Local,
            Personas = 2,
            Detalles = [new DetallePedidoLineRequest { ProductoId = activo.Id, Cantidad = 1 }]
        }, creadoPorUsuarioId: 1);

        activo.Activo = false;
        await db.SaveChangesAsync();

        var porActivoDesactivado = await service.ListAsync(
            new PedidoFilterQuery { ProductoId = activo.Id },
            1,
            RolesSistema.Admin);
        Assert.Single(porActivoDesactivado);
        Assert.Equal(pedido.Id, porActivoDesactivado[0].Id);

        var porInactivoSinPedidos = await service.ListAsync(
            new PedidoFilterQuery { ProductoId = inactivo.Id },
            1,
            RolesSistema.Admin);
        Assert.Empty(porInactivoSinPedidos);
    }

    [Fact]
    public async Task List_ProductoId_CombinesWithEstado()
    {
        var (service, _, activo, _, mesa) = CreateSut();
        var prep = await service.CreateAsync(new CreatePedidoRequest
        {
            Tipo = PedidoTipo.Local,
            Personas = 2,
            Detalles = [new DetallePedidoLineRequest { ProductoId = activo.Id, Cantidad = 1 }]
        }, creadoPorUsuarioId: 1);
        var listo = await service.CreateAsync(new CreatePedidoRequest
        {
            Tipo = PedidoTipo.ParaLlevar,
            Detalles = [new DetallePedidoLineRequest { ProductoId = activo.Id, Cantidad = 1 }]
        }, creadoPorUsuarioId: 1);
        await service.CambiarEstadoAsync(
            listo.Id,
            new CambiarEstadoPedidoRequest { Estado = PedidoEstado.Listo },
            1,
            RolesSistema.Admin);

        var list = await service.ListAsync(
            new PedidoFilterQuery { ProductoId = activo.Id, Estado = PedidoEstado.Listo },
            1,
            RolesSistema.Admin);

        Assert.Single(list);
        Assert.Equal(listo.Id, list[0].Id);
        Assert.DoesNotContain(list, p => p.Id == prep.Id);
    }

    [Fact]
    public async Task List_Cliente_ProductoId_AppliesToOwnScope()
    {
        var (service, db, activo, _, mesa) = CreateSut();
        var otro = new Producto
        {
            Nombre = "Flan",
            Precio = 700m,
            Categoria = "Postres",
            Activo = true
        };
        db.Productos.Add(otro);
        await db.SaveChangesAsync();

        var propioConActivo = await service.CreateAsync(new CreatePedidoRequest
        {
            Tipo = PedidoTipo.Local,
            Personas = 2,
            Detalles = [new DetallePedidoLineRequest { ProductoId = activo.Id, Cantidad = 1 }]
        }, creadoPorUsuarioId: 20);
        await service.CreateAsync(new CreatePedidoRequest
        {
            Tipo = PedidoTipo.ParaLlevar,
            Detalles = [new DetallePedidoLineRequest { ProductoId = otro.Id, Cantidad = 1 }]
        }, creadoPorUsuarioId: 20);
        await service.CreateAsync(new CreatePedidoRequest
        {
            Tipo = PedidoTipo.ParaLlevar,
            Detalles = [new DetallePedidoLineRequest { ProductoId = activo.Id, Cantidad = 1 }]
        }, creadoPorUsuarioId: 99);

        var list = await service.ListAsync(
            new PedidoFilterQuery { ProductoId = activo.Id },
            usuarioId: 20,
            rol: RolesSistema.Cliente);

        Assert.Single(list);
        Assert.Equal(propioConActivo.Id, list[0].Id);

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            service.ListAsync(
                new PedidoFilterQuery { ProductoId = 0 },
                usuarioId: 20,
                rol: RolesSistema.Cliente));
        Assert.Equal(400, ex.StatusCode);
    }

    [Fact]
    public async Task List_OrdenDefault_RecientesPrimero()
    {
        var (service, db, activo, _, mesa) = CreateSut();
        var primero = await service.CreateAsync(new CreatePedidoRequest
        {
            Tipo = PedidoTipo.Local,
            Personas = 2,
            Detalles = [new DetallePedidoLineRequest { ProductoId = activo.Id, Cantidad = 1 }]
        }, creadoPorUsuarioId: 1);
        var segundo = await service.CreateAsync(new CreatePedidoRequest
        {
            Tipo = PedidoTipo.ParaLlevar,
            Detalles = [new DetallePedidoLineRequest { ProductoId = activo.Id, Cantidad = 1 }]
        }, creadoPorUsuarioId: 1);

        var e1 = await db.Pedidos.FindAsync(primero.Id);
        var e2 = await db.Pedidos.FindAsync(segundo.Id);
        e1!.FechaCreacion = new DateTime(2026, 1, 1, 10, 0, 0, DateTimeKind.Utc);
        e2!.FechaCreacion = new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);
        await db.SaveChangesAsync();

        var omitido = await service.ListAsync(new PedidoFilterQuery(), 1, RolesSistema.Admin);
        Assert.Equal(new[] { segundo.Id, primero.Id }, omitido.Select(p => p.Id).ToArray());

        var recientes = await service.ListAsync(
            new PedidoFilterQuery { Orden = "recientes" },
            1,
            RolesSistema.Admin);
        Assert.Equal(new[] { segundo.Id, primero.Id }, recientes.Select(p => p.Id).ToArray());
    }

    [Fact]
    public async Task List_OrdenAntiguos_AscFechaEId()
    {
        var (service, db, activo, _, mesa) = CreateSut();
        var primero = await service.CreateAsync(new CreatePedidoRequest
        {
            Tipo = PedidoTipo.Local,
            Personas = 2,
            Detalles = [new DetallePedidoLineRequest { ProductoId = activo.Id, Cantidad = 1 }]
        }, creadoPorUsuarioId: 1);
        var segundo = await service.CreateAsync(new CreatePedidoRequest
        {
            Tipo = PedidoTipo.ParaLlevar,
            Detalles = [new DetallePedidoLineRequest { ProductoId = activo.Id, Cantidad = 1 }]
        }, creadoPorUsuarioId: 1);

        var e1 = await db.Pedidos.FindAsync(primero.Id);
        var e2 = await db.Pedidos.FindAsync(segundo.Id);
        e1!.FechaCreacion = new DateTime(2026, 1, 1, 10, 0, 0, DateTimeKind.Utc);
        e2!.FechaCreacion = new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);
        await db.SaveChangesAsync();

        var list = await service.ListAsync(
            new PedidoFilterQuery { Orden = "antiguos" },
            1,
            RolesSistema.Admin);
        Assert.Equal(new[] { primero.Id, segundo.Id }, list.Select(p => p.Id).ToArray());
    }

    [Fact]
    public async Task List_OrdenInvalido_Throws400()
    {
        var (service, _, _, _, _) = CreateSut();

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            service.ListAsync(new PedidoFilterQuery { Orden = "fecha" }, 1, RolesSistema.Admin));

        Assert.Equal(400, ex.StatusCode);
        Assert.Equal("orden debe ser recientes o antiguos.", ex.Message);
    }

    private static async Task AddPagoAsync(
        AppDbContext db,
        int pedidoId,
        decimal monto,
        string estado)
    {
        var caja = await db.Cajas.FirstOrDefaultAsync();
        if (caja is null)
        {
            caja = new Caja { Fecha = DateOnly.FromDateTime(DateTime.UtcNow) };
            db.Cajas.Add(caja);
            await db.SaveChangesAsync();
        }

        db.Pagos.Add(new Pago
        {
            PedidoId = pedidoId,
            Metodo = PagoMetodo.Efectivo,
            Estado = estado,
            Monto = monto,
            FechaPago = DateTime.UtcNow,
            CajaId = caja.Id
        });
        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task Create_PromocionGeneral_NoCambiaTotal_YSinCliente()
    {
        var (service, db, activo, _, mesa) = CreateSut();
        var general = AddPromo(db, "Cortesía", PromocionAlcance.General, 1, activo.Id);

        var created = await service.CreateAsync(new CreatePedidoRequest
        {
            Tipo = PedidoTipo.Local,
            Personas = 2,
            PromocionId = general.Id,
            Detalles = [new DetallePedidoLineRequest { ProductoId = activo.Id, Cantidad = 2 }]
        }, creadoPorUsuarioId: 7, rol: RolesSistema.Empleado);

        Assert.Equal(2000m, created.Subtotal);
        Assert.Equal(2000m, created.Total);
        Assert.Equal(general.Id, created.PromocionId);
        Assert.Equal("Cortesía", created.PromocionNombre);
        Assert.Equal(PromocionAlcance.General, created.PromocionAlcance);
    }

    [Fact]
    public async Task Create_PromocionDeCliente_SoloSiElMultiploYaEstaCumplido()
    {
        var (service, db, activo, _, mesa) = CreateSut();
        var cliente = await AddClienteAsync(db, "Ana", "11", visitas: 1);
        await AddCobradoAsync(db, cliente.Id, mesa.Id);
        var cadaUno = AddPromo(db, "Bebida", PromocionAlcance.Cliente, 1, activo.Id);
        var cadaCinco = AddPromo(db, "Comida", PromocionAlcance.Cliente, 5, activo.Id);

        var ok = await service.CreateAsync(new CreatePedidoRequest
        {
            Tipo = PedidoTipo.Local,
            Personas = 2,
            ClienteId = cliente.Id,
            PromocionId = cadaUno.Id,
            Detalles = [new DetallePedidoLineRequest { ProductoId = activo.Id, Cantidad = 1 }]
        }, creadoPorUsuarioId: 7, rol: RolesSistema.Empleado);

        Assert.Equal(1000m, ok.Total);
        Assert.Equal(cadaUno.Id, ok.PromocionId);

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            service.CreateAsync(new CreatePedidoRequest
            {
                Tipo = PedidoTipo.ParaLlevar,
                ClienteId = cliente.Id,
                PromocionId = cadaCinco.Id,
                Detalles = [new DetallePedidoLineRequest { ProductoId = activo.Id, Cantidad = 1 }]
            }, creadoPorUsuarioId: 7, rol: RolesSistema.Empleado));

        Assert.Equal(400, ex.StatusCode);
    }

    [Fact]
    public async Task Create_Cliente_ReclamaPromocionGeneral_CobraConDescuentoPedidoApartado()
    {
        var (service, db, activo, _, _) = CreateSut();
        var ficha = await AddClienteAsync(db, "Ana", "11", visitas: 0);
        ficha.UsuarioId = 20;
        await db.SaveChangesAsync();
        var general = AddPromo(db, "Cortesía", PromocionAlcance.General, 1, activo.Id);

        var created = await service.CreateAsync(new CreatePedidoRequest
        {
            Tipo = PedidoTipo.ParaLlevar,
            PromocionId = general.Id,
            Detalles = []
        }, creadoPorUsuarioId: 20, rol: RolesSistema.Cliente);

        Assert.Equal(1000m, created.Subtotal);
        Assert.Equal(500m, created.Total);
        Assert.Equal(500m, created.DescuentoMonto);
        Assert.Single(created.Detalles);
        Assert.Equal(activo.Id, created.Detalles[0].ProductoId);
        Assert.Equal(1, created.Detalles[0].Cantidad);
        Assert.Equal(1000m, created.Detalles[0].PrecioUnitario);
        Assert.Equal(general.Id, created.PromocionId);
        Assert.Equal(ficha.Id, created.ClienteId);
    }

    [Fact]
    public async Task Create_Cliente_NoReclamaLaMismaPromocionDosVeces()
    {
        var (service, db, activo, _, _) = CreateSut();
        var ficha = await AddClienteAsync(db, "Ana", "11", visitas: 0);
        ficha.UsuarioId = 20;
        await db.SaveChangesAsync();
        var general = AddPromo(db, "Cortesía", PromocionAlcance.General, 1, activo.Id);

        var primero = await service.CreateAsync(new CreatePedidoRequest
        {
            Tipo = PedidoTipo.ParaLlevar,
            PromocionId = general.Id,
            Detalles = []
        }, creadoPorUsuarioId: 20, rol: RolesSistema.Cliente);

        Assert.Equal(general.Id, primero.PromocionId);

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            service.CreateAsync(new CreatePedidoRequest
            {
                Tipo = PedidoTipo.ParaLlevar,
                PromocionId = general.Id,
                Detalles = []
            }, creadoPorUsuarioId: 20, rol: RolesSistema.Cliente));

        Assert.Equal(400, ex.StatusCode);
        Assert.Equal("Ya reclamaste esta promoción.", ex.Message);
        Assert.Equal(1, await db.Pedidos.CountAsync(p => p.PromocionId == general.Id));
    }

    [Fact]
    public async Task Create_Cliente_PromocionCancelada_PermiteReclamarDeNuevo()
    {
        var (service, db, activo, _, _) = CreateSut();
        var ficha = await AddClienteAsync(db, "Ana", "11", visitas: 0);
        ficha.UsuarioId = 20;
        await db.SaveChangesAsync();
        var general = AddPromo(db, "Cortesía", PromocionAlcance.General, 1, activo.Id);

        var primero = await service.CreateAsync(new CreatePedidoRequest
        {
            Tipo = PedidoTipo.ParaLlevar,
            PromocionId = general.Id,
            Detalles = []
        }, creadoPorUsuarioId: 20, rol: RolesSistema.Cliente);

        await service.CambiarEstadoAsync(
            primero.Id,
            new CambiarEstadoPedidoRequest { Estado = PedidoEstado.Cancelado },
            usuarioId: 20,
            rol: RolesSistema.Cliente);

        var segundo = await service.CreateAsync(new CreatePedidoRequest
        {
            Tipo = PedidoTipo.ParaLlevar,
            PromocionId = general.Id,
            Detalles = []
        }, creadoPorUsuarioId: 20, rol: RolesSistema.Cliente);

        Assert.Equal(general.Id, segundo.PromocionId);
        Assert.NotEqual(primero.Id, segundo.Id);
        Assert.Equal(2, await db.Pedidos.CountAsync(p => p.PromocionId == general.Id));
        Assert.Equal(PedidoEstado.EnPreparacion, segundo.Estado);
    }

    [Fact]
    public async Task Create_Cliente_PromocionCobrada_SigueSinPoderReclamarDeNuevo()
    {
        var (service, db, activo, _, _) = CreateSut();
        var ficha = await AddClienteAsync(db, "Ana", "11", visitas: 0);
        ficha.UsuarioId = 20;
        await db.SaveChangesAsync();
        var general = AddPromo(db, "Cortesía", PromocionAlcance.General, 1, activo.Id);

        var primero = await service.CreateAsync(new CreatePedidoRequest
        {
            Tipo = PedidoTipo.ParaLlevar,
            PromocionId = general.Id,
            Detalles = []
        }, creadoPorUsuarioId: 20, rol: RolesSistema.Cliente);

        var pedido = await db.Pedidos.SingleAsync(p => p.Id == primero.Id);
        pedido.Estado = PedidoEstado.Cobrado;
        await db.SaveChangesAsync();

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            service.CreateAsync(new CreatePedidoRequest
            {
                Tipo = PedidoTipo.ParaLlevar,
                PromocionId = general.Id,
                Detalles = []
            }, creadoPorUsuarioId: 20, rol: RolesSistema.Cliente));

        Assert.Equal(400, ex.StatusCode);
        Assert.Equal("Ya reclamaste esta promoción.", ex.Message);
        Assert.Equal(1, await db.Pedidos.CountAsync(p => p.PromocionId == general.Id));
    }

    [Fact]
    public async Task Create_Cliente_PuedeReclamarAunqueStaffAnotoLaMismaPromocion()
    {
        var (service, db, activo, _, _) = CreateSut();
        var ficha = await AddClienteAsync(db, "Ana", "11", visitas: 0);
        ficha.UsuarioId = 20;
        await db.SaveChangesAsync();
        var general = AddPromo(db, "Cortesía", PromocionAlcance.General, 1, activo.Id);

        await service.CreateAsync(new CreatePedidoRequest
        {
            Tipo = PedidoTipo.Local,
            Personas = 2,
            ClienteId = ficha.Id,
            PromocionId = general.Id,
            Detalles = [new DetallePedidoLineRequest { ProductoId = activo.Id, Cantidad = 1 }]
        }, creadoPorUsuarioId: 7, rol: RolesSistema.Empleado);

        var reclamo = await service.CreateAsync(new CreatePedidoRequest
        {
            Tipo = PedidoTipo.ParaLlevar,
            PromocionId = general.Id,
            Detalles = []
        }, creadoPorUsuarioId: 20, rol: RolesSistema.Cliente);

        Assert.Equal(general.Id, reclamo.PromocionId);
        Assert.Equal(20, reclamo.CreadoPorUsuarioId);
    }

    [Fact]
    public async Task List_PedidoPromoSinDetalles_CompletaProductosYDescuentoCincuenta()
    {
        var (service, db, activo, _, _) = CreateSut();
        var ficha = await AddClienteAsync(db, "Ana", "11", visitas: 0);
        ficha.UsuarioId = 20;
        await db.SaveChangesAsync();
        var general = AddPromo(db, "Cortesía", PromocionAlcance.General, 1, activo.Id);

        db.Pedidos.Add(new Pedido
        {
            Tipo = PedidoTipo.Local,
            Estado = PedidoEstado.EnPreparacion,
            Subtotal = 1000m,
            Total = 0m,
            ClienteId = ficha.Id,
            PromocionId = general.Id,
            Personas = 1,
            CreadoPorUsuarioId = 20,
            FechaCreacion = DateTime.UtcNow
        });
        await db.SaveChangesAsync();

        var list = await service.ListAsync(new PedidoFilterQuery(), 20, RolesSistema.Cliente);
        var row = Assert.Single(list);
        var detalle = Assert.Single(row.Detalles);
        Assert.Equal(activo.Id, detalle.ProductoId);
        Assert.Equal("Empanada", detalle.ProductoNombre);
        Assert.Equal(1, detalle.Cantidad);
        Assert.Equal(1000m, row.Subtotal);
        Assert.Equal(500m, row.Total);
        Assert.Equal(500m, row.DescuentoMonto);
        Assert.Equal(1, await db.DetallePedidos.CountAsync(d => d.PedidoId == row.Id));
    }

    [Fact]
    public async Task GetById_PedidoPromoSinDetalles_CompletaProductosIncluidos()
    {
        var (service, db, activo, _, _) = CreateSut();
        var general = AddPromo(db, "Cortesía", PromocionAlcance.General, 1, activo.Id);
        var pedido = new Pedido
        {
            Tipo = PedidoTipo.Local,
            Estado = PedidoEstado.EnPreparacion,
            Subtotal = 1000m,
            Total = 500m,
            PromocionId = general.Id,
            Personas = 1,
            CreadoPorUsuarioId = 7,
            FechaCreacion = DateTime.UtcNow
        };
        db.Pedidos.Add(pedido);
        await db.SaveChangesAsync();

        var loaded = await service.GetByIdAsync(pedido.Id, 7, RolesSistema.Admin);
        Assert.NotNull(loaded);
        var detalle = Assert.Single(loaded.Detalles);
        Assert.Equal(activo.Id, detalle.ProductoId);
        Assert.Equal("Empanada", detalle.ProductoNombre);
        Assert.Equal(500m, loaded.Total);
        Assert.Equal(500m, loaded.DescuentoMonto);
    }

    [Fact]
    public async Task Create_Cliente_NoMezclaPromocionConLineasDeMenu()
    {
        var (service, db, activo, _, _) = CreateSut();
        var ficha = await AddClienteAsync(db, "Ana", "11", visitas: 0);
        ficha.UsuarioId = 20;
        await db.SaveChangesAsync();
        var general = AddPromo(db, "Cortesía", PromocionAlcance.General, 1, activo.Id);

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            service.CreateAsync(new CreatePedidoRequest
            {
                Tipo = PedidoTipo.ParaLlevar,
                PromocionId = general.Id,
                Detalles = [new DetallePedidoLineRequest { ProductoId = activo.Id, Cantidad = 1 }]
            }, creadoPorUsuarioId: 20, rol: RolesSistema.Cliente));

        Assert.Equal(400, ex.StatusCode);
    }

    [Fact]
    public async Task Create_Cliente_NoReclamaPromocionFueraDeMultiplo()
    {
        var (service, db, activo, _, mesa) = CreateSut();
        var ficha = await AddClienteAsync(db, "Ana", "11", visitas: 0);
        ficha.UsuarioId = 20;
        await db.SaveChangesAsync();
        await AddCobradoAsync(db, ficha.Id, mesa.Id);
        var cadaCinco = AddPromo(db, "Comida", PromocionAlcance.Cliente, 5, activo.Id);

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            service.CreateAsync(new CreatePedidoRequest
            {
                Tipo = PedidoTipo.ParaLlevar,
                PromocionId = cadaCinco.Id,
                Detalles = [new DetallePedidoLineRequest { ProductoId = activo.Id, Cantidad = 1 }]
            }, creadoPorUsuarioId: 20, rol: RolesSistema.Cliente));

        Assert.Equal(400, ex.StatusCode);
    }

    [Fact]
    public async Task ListDisponibles_GeneralSiempre_YLaDelClienteSoloEnElMultiplo()
    {
        var (service, db, _, _, mesa) = CreateSut();
        var cliente = await AddClienteAsync(db, "Ana", "11", visitas: 1);
        await AddCobradoAsync(db, cliente.Id, mesa.Id);
        var producto = db.Productos.Single(p => p.Activo);
        AddPromo(db, "Cortesía", PromocionAlcance.General, 1, producto.Id);
        AddPromo(db, "Bebida", PromocionAlcance.Cliente, 1, producto.Id);
        AddPromo(db, "Comida", PromocionAlcance.Cliente, 5, producto.Id);

        var delCliente = await service.ListPromocionesDisponiblesAsync(cliente.Id, RolesSistema.Empleado);
        Assert.Equal(2, delCliente.Count);
        Assert.Contains(delCliente, p => p.Alcance == PromocionAlcance.General);
        Assert.Contains(delCliente, p => p.Nombre == "Bebida");

        var sinCliente = await service.ListPromocionesDisponiblesAsync(null, RolesSistema.Empleado);
        var soloGeneral = Assert.Single(sinCliente);
        Assert.Equal(PromocionAlcance.General, soloGeneral.Alcance);
    }

    [Fact]
    public async Task Update_CambiaPromocion_SinTocarElTotal()
    {
        var (service, db, activo, _, mesa) = CreateSut();
        var general = AddPromo(db, "Cortesía", PromocionAlcance.General, 1, activo.Id);
        var created = await service.CreateAsync(new CreatePedidoRequest
        {
            Tipo = PedidoTipo.Local,
            Personas = 2,
            Detalles = [new DetallePedidoLineRequest { ProductoId = activo.Id, Cantidad = 1 }]
        }, creadoPorUsuarioId: 7, rol: RolesSistema.Empleado);

        var updated = await service.UpdateAsync(
            created.Id,
            new UpdatePedidoRequest
            {
                Tipo = PedidoTipo.Local,
                Personas = 2,
                PromocionId = general.Id,
                Detalles = [new DetallePedidoLineRequest { ProductoId = activo.Id, Cantidad = 1 }]
            },
            usuarioId: 7,
            rol: RolesSistema.Empleado);

        Assert.Equal(1000m, updated.Subtotal);
        Assert.Equal(1000m, updated.Total);
        Assert.Equal(general.Id, updated.PromocionId);
    }

    [Fact]
    public async Task Create_Cliente_AtaFichaVinculada_EIgnoraClienteIdDelBody()
    {
        var (service, db, activo, _, _) = CreateSut();
        var ficha = await AddClienteAsync(db, "Ana", "11", visitas: 0);
        ficha.UsuarioId = 20;
        var otra = await AddClienteAsync(db, "Otra", "22", visitas: 4);
        await db.SaveChangesAsync();

        var created = await service.CreateAsync(new CreatePedidoRequest
        {
            Tipo = PedidoTipo.ParaLlevar,
            ClienteId = otra.Id,
            Detalles = [new DetallePedidoLineRequest { ProductoId = activo.Id, Cantidad = 1 }]
        }, creadoPorUsuarioId: 20, rol: RolesSistema.Cliente);

        Assert.Equal(ficha.Id, created.ClienteId);
        Assert.Equal(20, created.CreadoPorUsuarioId);
        Assert.Equal(1000m, created.Total);
    }

    [Fact]
    public async Task Create_Cliente_SinFicha_ClienteIdNull()
    {
        var (service, db, activo, _, _) = CreateSut();
        var otra = await AddClienteAsync(db, "Walkin", "33", visitas: 0);

        var created = await service.CreateAsync(new CreatePedidoRequest
        {
            Tipo = PedidoTipo.ParaLlevar,
            ClienteId = otra.Id,
            Detalles = [new DetallePedidoLineRequest { ProductoId = activo.Id, Cantidad = 1 }]
        }, creadoPorUsuarioId: 30, rol: RolesSistema.Cliente);

        Assert.Null(created.ClienteId);
    }

    private static Promocion AddPromo(
        AppDbContext db,
        string nombre,
        string alcance,
        int comprasCada,
        int productoId)
    {
        var hoy = DateOnly.FromDateTime(DateTime.UtcNow);
        var promo = new Promocion
        {
            Nombre = nombre,
            Descripcion = "Texto de la promoción de prueba.",
            Tipo = PromocionTipo.Comida,
            Alcance = alcance,
            ComprasCada = comprasCada,
            VigenteDesde = hoy,
            VigenteHasta = hoy,
            Activo = true,
            Productos = [new PromocionProducto { ProductoId = productoId }]
        };
        db.Promociones.Add(promo);
        db.SaveChanges();
        return promo;
    }

    private static async Task AddCobradoAsync(AppDbContext db, int clienteId, int mesaId)
    {
        db.Pedidos.Add(new Pedido
        {
            Tipo = PedidoTipo.Local,
            Estado = PedidoEstado.Cobrado,
            Subtotal = 1000m,
            Total = 1000m,
            ClienteId = clienteId,
            MesaId = mesaId,
            CreadoPorUsuarioId = 1,
            FechaCreacion = DateTime.UtcNow
        });
        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task List_CancelaEnPreparacionYListo_PasadasDosHoras()
    {
        var (service, db, activo, _, _) = CreateSut();
        var viejoPrep = await service.CreateAsync(new CreatePedidoRequest
        {
            Tipo = PedidoTipo.ParaLlevar,
            Detalles = [new DetallePedidoLineRequest { ProductoId = activo.Id, Cantidad = 1 }]
        }, creadoPorUsuarioId: 1);
        var viejoListo = await service.CreateAsync(new CreatePedidoRequest
        {
            Tipo = PedidoTipo.ParaLlevar,
            Detalles = [new DetallePedidoLineRequest { ProductoId = activo.Id, Cantidad = 1 }]
        }, creadoPorUsuarioId: 1);
        await service.CambiarEstadoAsync(
            viejoListo.Id,
            new CambiarEstadoPedidoRequest { Estado = PedidoEstado.Listo },
            1,
            RolesSistema.Admin);
        var reciente = await service.CreateAsync(new CreatePedidoRequest
        {
            Tipo = PedidoTipo.ParaLlevar,
            Detalles = [new DetallePedidoLineRequest { ProductoId = activo.Id, Cantidad = 1 }]
        }, creadoPorUsuarioId: 1);
        var entregado = await service.CreateAsync(new CreatePedidoRequest
        {
            Tipo = PedidoTipo.ParaLlevar,
            Detalles = [new DetallePedidoLineRequest { ProductoId = activo.Id, Cantidad = 1 }]
        }, creadoPorUsuarioId: 1);
        await service.CambiarEstadoAsync(
            entregado.Id,
            new CambiarEstadoPedidoRequest { Estado = PedidoEstado.Listo },
            1,
            RolesSistema.Admin);
        await service.CambiarEstadoAsync(
            entregado.Id,
            new CambiarEstadoPedidoRequest { Estado = PedidoEstado.Entregado },
            1,
            RolesSistema.Admin);

        var limite = DateTime.UtcNow.AddHours(-2).AddMinutes(-1);
        foreach (var id in new[] { viejoPrep.Id, viejoListo.Id, entregado.Id })
        {
            var row = await db.Pedidos.FirstAsync(p => p.Id == id);
            row.FechaCreacion = limite;
        }
        await db.SaveChangesAsync();

        var list = await service.ListAsync(new PedidoFilterQuery(), 1, RolesSistema.Admin);
        Assert.Equal(PedidoEstado.Cancelado, list.Single(p => p.Id == viejoPrep.Id).Estado);
        Assert.Equal(PedidoEstado.Cancelado, list.Single(p => p.Id == viejoListo.Id).Estado);
        Assert.Equal(PedidoEstado.EnPreparacion, list.Single(p => p.Id == reciente.Id).Estado);
        Assert.Equal(PedidoEstado.Entregado, list.Single(p => p.Id == entregado.Id).Estado);
    }

    [Fact]
    public async Task GetById_NoCancela_AntesDeDosHoras()
    {
        var (service, db, activo, _, _) = CreateSut();
        var created = await service.CreateAsync(new CreatePedidoRequest
        {
            Tipo = PedidoTipo.ParaLlevar,
            Detalles = [new DetallePedidoLineRequest { ProductoId = activo.Id, Cantidad = 1 }]
        }, creadoPorUsuarioId: 1);

        var row = await db.Pedidos.FirstAsync(p => p.Id == created.Id);
        row.FechaCreacion = DateTime.UtcNow.AddHours(-2).AddMinutes(1);
        await db.SaveChangesAsync();

        var loaded = await service.GetByIdAsync(created.Id, 1, RolesSistema.Admin);
        Assert.Equal(PedidoEstado.EnPreparacion, loaded!.Estado);
    }

    private static async Task<Cliente> AddClienteAsync(
        AppDbContext db,
        string nombre,
        string telefono,
        int visitas,
        bool activo = true)
    {
        var cliente = new Cliente
        {
            Nombre = nombre,
            Telefono = telefono,
            Visitas = visitas,
            Activo = activo
        };
        db.Clientes.Add(cliente);
        await db.SaveChangesAsync();
        return cliente;
    }
}
