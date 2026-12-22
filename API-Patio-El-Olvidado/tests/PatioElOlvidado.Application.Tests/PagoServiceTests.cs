using Microsoft.EntityFrameworkCore;
using PatioElOlvidado.Application.Common;
using PatioElOlvidado.Application.DTOs.Pagos;
using PatioElOlvidado.Application.DTOs.Pedidos;
using PatioElOlvidado.Application.Interfaces;
using PatioElOlvidado.Application.Services;
using PatioElOlvidado.Domain.Entities;
using PatioElOlvidado.Domain.Enums;
using PatioElOlvidado.Infrastructure.Persistence;
using PatioElOlvidado.Infrastructure.Repositories;

namespace PatioElOlvidado.Application.Tests;

public class PagoServiceTests
{
    private sealed class NoOpReservaCobroVinculo : IReservaCobroVinculoService
    {
        public Task VincularAlCobroPedidoAsync(Pedido pedido, CancellationToken cancellationToken = default)
            => Task.CompletedTask;
    }

    private static readonly IReservaCobroVinculoService NoOpVinculo = new NoOpReservaCobroVinculo();

    private static async Task<(PagoService Pagos, PedidoService Pedidos, AppDbContext Db, Producto Producto, Pedido PedidoListo)> CreateSutWithPedidoListoAsync(
        decimal cantidad = 2)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        var db = new AppDbContext(options);

        var producto = new Producto
        {
            Nombre = "Empanada",
            Precio = 1000m,
            Categoria = "Entradas",
            Activo = true
        };
        db.Productos.Add(producto);
        var mesa = new Mesa { Numero = 1, Capacidad = 2, Ubicacion = "Ventana", AmbienteId = 1 };
        db.Mesas.Add(mesa);
        await db.SaveChangesAsync();

        var pedidoService = new PedidoService(
            new PedidoRepository(db),
            new ProductoRepository(db),
            new ClienteRepository(db),
            new PromocionRepository(db),
            new UnitOfWork(db));

        var created = await pedidoService.CreateAsync(new CreatePedidoRequest
        {
            Tipo = PedidoTipo.Local,
            Personas = 2,
            Detalles = [new DetallePedidoLineRequest { ProductoId = producto.Id, Cantidad = (int)cantidad }]
        }, creadoPorUsuarioId: 1);

        await pedidoService.CambiarEstadoAsync(
            created.Id,
            new CambiarEstadoPedidoRequest { Estado = PedidoEstado.Listo },
            1,
            RolesSistema.Admin);

        var pedido = await db.Pedidos.FirstAsync(p => p.Id == created.Id);

        var pagoService = new PagoService(
            new PagoRepository(db),
            new CajaRepository(db),
            new PedidoRepository(db),
            pedidoService,
            new ClienteRepository(db),
            NoOpVinculo,
            new UnitOfWork(db));

        return (pagoService, pedidoService, db, producto, pedido);
    }

    [Fact]
    public async Task Create_DivisionDeCuenta_HastaTotal_Ok()
    {
        var (pagos, _, db, _, pedido) = await CreateSutWithPedidoListoAsync();
        Assert.Equal(2000m, pedido.Total);

        var p1 = await pagos.CreateAsync(new CreatePagoRequest
        {
            PedidoId = pedido.Id,
            Metodo = PagoMetodo.Efectivo,
            Monto = 800m
        });
        var p2 = await pagos.CreateAsync(new CreatePagoRequest
        {
            PedidoId = pedido.Id,
            Metodo = PagoMetodo.Tarjeta,
            Monto = 1200m
        });

        Assert.Equal(PagoEstado.Completado, p1.Estado);
        Assert.Equal(PagoEstado.Completado, p2.Estado);
        Assert.Equal(2, await db.Pagos.CountAsync());
        Assert.Equal(2000m, await db.Pagos.Where(p => p.Estado == PagoEstado.Completado).SumAsync(p => p.Monto));
    }

    [Fact]
    public async Task Create_ExcedeTotal_Throws409()
    {
        var (pagos, _, _, _, pedido) = await CreateSutWithPedidoListoAsync();

        await pagos.CreateAsync(new CreatePagoRequest
        {
            PedidoId = pedido.Id,
            Metodo = PagoMetodo.Efectivo,
            Monto = 1500m
        });

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            pagos.CreateAsync(new CreatePagoRequest
            {
                PedidoId = pedido.Id,
                Metodo = PagoMetodo.Tarjeta,
                Monto = 600m
            }));

        Assert.Equal(409, ex.StatusCode);
    }

    [Fact]
    public async Task Create_RN08_UpsertCajaIncrementaPorMetodo()
    {
        var (pagos, _, db, _, pedido) = await CreateSutWithPedidoListoAsync();
        var hoy = DateOnly.FromDateTime(DateTime.UtcNow);

        await pagos.CreateAsync(new CreatePagoRequest
        {
            PedidoId = pedido.Id,
            Metodo = PagoMetodo.Efectivo,
            Monto = 500m
        });
        await pagos.CreateAsync(new CreatePagoRequest
        {
            PedidoId = pedido.Id,
            Metodo = PagoMetodo.Tarjeta,
            Monto = 700m
        });
        await pagos.CreateAsync(new CreatePagoRequest
        {
            PedidoId = pedido.Id,
            Metodo = PagoMetodo.Transferencia,
            Monto = 300m
        });

        var caja = await db.Cajas.SingleAsync(c => c.Fecha == hoy);
        Assert.Equal(500m, caja.TotalEfectivo);
        Assert.Equal(700m, caja.TotalTarjeta);
        Assert.Equal(300m, caja.TotalTransferencia);
        Assert.Equal(1500m, caja.Total);
    }

    [Fact]
    public async Task Create_PedidoEnPreparacion_Throws409()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        var db = new AppDbContext(options);
        var producto = new Producto
        {
            Nombre = "Bebida",
            Precio = 500m,
            Categoria = "Bebidas",
            Activo = true
        };
        db.Productos.Add(producto);
        var mesa = new Mesa { Numero = 1, Capacidad = 2, Ubicacion = "Ventana", AmbienteId = 1 };
        db.Mesas.Add(mesa);
        await db.SaveChangesAsync();

        var pedidoService = new PedidoService(
            new PedidoRepository(db),
            new ProductoRepository(db),
            new ClienteRepository(db),
            new PromocionRepository(db),
            new UnitOfWork(db));
        var created = await pedidoService.CreateAsync(new CreatePedidoRequest
        {
            Tipo = PedidoTipo.Local,
            Personas = 2,
            Detalles = [new DetallePedidoLineRequest { ProductoId = producto.Id, Cantidad = 1 }]
        }, 1);

        var pagoService = new PagoService(
            new PagoRepository(db),
            new CajaRepository(db),
            new PedidoRepository(db),
            pedidoService,
            new ClienteRepository(db),
            NoOpVinculo,
            new UnitOfWork(db));

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            pagoService.CreateAsync(new CreatePagoRequest
            {
                PedidoId = created.Id,
                Metodo = PagoMetodo.Efectivo,
                Monto = 500m
            }));
        Assert.Equal(409, ex.StatusCode);
    }

    [Fact]
    public async Task Anular_RevierteCaja_RN08()
    {
        var (pagos, _, db, _, pedido) = await CreateSutWithPedidoListoAsync();

        var pago = await pagos.CreateAsync(new CreatePagoRequest
        {
            PedidoId = pedido.Id,
            Metodo = PagoMetodo.Tarjeta,
            Monto = 1000m
        });

        var anulado = await pagos.AnularAsync(pago.Id);
        Assert.Equal(PagoEstado.Anulado, anulado.Estado);

        var caja = await db.Cajas.SingleAsync();
        Assert.Equal(0m, caja.TotalTarjeta);
    }

    [Fact]
    public async Task Create_PedidoEntregado_Ok()
    {
        var (pagos, pedidos, _, _, pedido) = await CreateSutWithPedidoListoAsync(cantidad: 1);

        await pedidos.CambiarEstadoAsync(
            pedido.Id,
            new CambiarEstadoPedidoRequest { Estado = PedidoEstado.Entregado },
            1,
            RolesSistema.Admin);

        var pago = await pagos.CreateAsync(new CreatePagoRequest
        {
            PedidoId = pedido.Id,
            Metodo = PagoMetodo.Transferencia,
            Monto = 1000m
        });

        Assert.Equal(PagoEstado.Completado, pago.Estado);
        Assert.Equal(1000m, pago.Monto);
    }

    [Fact]
    public async Task Create_CobroCompleto_IncrementaVisitasUnaVez_RN05()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        var db = new AppDbContext(options);

        var producto = new Producto
        {
            Nombre = "Empanada",
            Precio = 1000m,
            Categoria = "Entradas",
            Activo = true
        };
        var cliente = new Cliente
        {
            Nombre = "Visitante",
            Telefono = "555",
            Visitas = 2,
            Activo = true
        };
        db.Productos.Add(producto);
        db.Clientes.Add(cliente);
        var mesa = new Mesa { Numero = 1, Capacidad = 2, Ubicacion = "Ventana", AmbienteId = 1 };
        db.Mesas.Add(mesa);
        await db.SaveChangesAsync();

        var pedidos = new PedidoService(
            new PedidoRepository(db),
            new ProductoRepository(db),
            new ClienteRepository(db),
            new PromocionRepository(db),
            new UnitOfWork(db));
        var pagos = new PagoService(
            new PagoRepository(db),
            new CajaRepository(db),
            new PedidoRepository(db),
            pedidos,
            new ClienteRepository(db),
            NoOpVinculo,
            new UnitOfWork(db));

        var created = await pedidos.CreateAsync(new CreatePedidoRequest
        {
            Tipo = PedidoTipo.Local,
            Personas = 2,
            ClienteId = cliente.Id,
            Detalles = [new DetallePedidoLineRequest { ProductoId = producto.Id, Cantidad = 2 }]
        }, 1);
        await pedidos.CambiarEstadoAsync(
            created.Id,
            new CambiarEstadoPedidoRequest { Estado = PedidoEstado.Listo },
            1,
            RolesSistema.Admin);

        await pagos.CreateAsync(new CreatePagoRequest
        {
            PedidoId = created.Id,
            Metodo = PagoMetodo.Efectivo,
            Monto = 800m
        });
        Assert.Equal(2, (await db.Clientes.FirstAsync(c => c.Id == cliente.Id)).Visitas);

        await pagos.CreateAsync(new CreatePagoRequest
        {
            PedidoId = created.Id,
            Metodo = PagoMetodo.Tarjeta,
            Monto = 1200m
        });

        var updatedCliente = await db.Clientes.FirstAsync(c => c.Id == cliente.Id);
        var pedido = await db.Pedidos.FirstAsync(p => p.Id == created.Id);
        Assert.Equal(3, updatedCliente.Visitas);
        Assert.True(pedido.VisitaContabilizada);
        Assert.Equal(PedidoEstado.Cobrado, pedido.Estado);
        Assert.Equal(PedidoEstado.Listo, pedido.EstadoAntesDeCobrado);
    }

    [Fact]
    public async Task Create_CobroCompleto_ListoPasaACobrado_RN17()
    {
        var (pagos, _, db, _, pedido) = await CreateSutWithPedidoListoAsync();

        await pagos.CreateAsync(new CreatePagoRequest
        {
            PedidoId = pedido.Id,
            Metodo = PagoMetodo.Efectivo,
            Monto = 2000m
        });

        var actualizado = await db.Pedidos.FirstAsync(p => p.Id == pedido.Id);
        Assert.Equal(PedidoEstado.Cobrado, actualizado.Estado);
        Assert.Equal(PedidoEstado.Listo, actualizado.EstadoAntesDeCobrado);
    }

    [Fact]
    public async Task Create_CobroCompleto_EntregadoPasaACobrado_RN17()
    {
        var (pagos, pedidos, db, _, pedido) = await CreateSutWithPedidoListoAsync(cantidad: 1);
        await pedidos.CambiarEstadoAsync(
            pedido.Id,
            new CambiarEstadoPedidoRequest { Estado = PedidoEstado.Entregado },
            1,
            RolesSistema.Admin);

        await pagos.CreateAsync(new CreatePagoRequest
        {
            PedidoId = pedido.Id,
            Metodo = PagoMetodo.Tarjeta,
            Monto = 1000m
        });

        var actualizado = await db.Pedidos.FirstAsync(p => p.Id == pedido.Id);
        Assert.Equal(PedidoEstado.Cobrado, actualizado.Estado);
        Assert.Equal(PedidoEstado.Entregado, actualizado.EstadoAntesDeCobrado);
    }

    [Fact]
    public async Task Create_CobroParcial_NoCambiaEstado_RN17()
    {
        var (pagos, _, db, _, pedido) = await CreateSutWithPedidoListoAsync();

        await pagos.CreateAsync(new CreatePagoRequest
        {
            PedidoId = pedido.Id,
            Metodo = PagoMetodo.Efectivo,
            Monto = 800m
        });

        var actualizado = await db.Pedidos.FirstAsync(p => p.Id == pedido.Id);
        Assert.Equal(PedidoEstado.Listo, actualizado.Estado);
        Assert.Null(actualizado.EstadoAntesDeCobrado);
    }

    [Fact]
    public async Task Create_PedidoCobrado_Throws409_RN17()
    {
        var (pagos, _, _, _, pedido) = await CreateSutWithPedidoListoAsync();
        await pagos.CreateAsync(new CreatePagoRequest
        {
            PedidoId = pedido.Id,
            Metodo = PagoMetodo.Efectivo,
            Monto = 2000m
        });

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            pagos.CreateAsync(new CreatePagoRequest
            {
                PedidoId = pedido.Id,
                Metodo = PagoMetodo.Tarjeta,
                Monto = 1m
            }));

        Assert.Equal(409, ex.StatusCode);
    }

    [Fact]
    public async Task Anular_CobradoConSaldo_RestauraEstadoAntesDeCobrado_RN17()
    {
        var (pagos, _, db, _, pedido) = await CreateSutWithPedidoListoAsync();
        var pago = await pagos.CreateAsync(new CreatePagoRequest
        {
            PedidoId = pedido.Id,
            Metodo = PagoMetodo.Efectivo,
            Monto = 2000m
        });

        await pagos.AnularAsync(pago.Id);

        var actualizado = await db.Pedidos.FirstAsync(p => p.Id == pedido.Id);
        Assert.Equal(PedidoEstado.Listo, actualizado.Estado);
        Assert.Null(actualizado.EstadoAntesDeCobrado);
    }

    [Fact]
    public async Task Anular_CobradoEntregado_RestauraEntregado_RN17()
    {
        var (pagos, pedidos, db, _, pedido) = await CreateSutWithPedidoListoAsync(cantidad: 1);
        await pedidos.CambiarEstadoAsync(
            pedido.Id,
            new CambiarEstadoPedidoRequest { Estado = PedidoEstado.Entregado },
            1,
            RolesSistema.Admin);
        var pago = await pagos.CreateAsync(new CreatePagoRequest
        {
            PedidoId = pedido.Id,
            Metodo = PagoMetodo.Transferencia,
            Monto = 1000m
        });

        await pagos.AnularAsync(pago.Id);

        var actualizado = await db.Pedidos.FirstAsync(p => p.Id == pedido.Id);
        Assert.Equal(PedidoEstado.Entregado, actualizado.Estado);
        Assert.Null(actualizado.EstadoAntesDeCobrado);
    }

    [Fact]
    public async Task Anular_ParcialNuncaCobrado_NoCambiaEstado_RN17()
    {
        var (pagos, _, db, _, pedido) = await CreateSutWithPedidoListoAsync();
        var pago = await pagos.CreateAsync(new CreatePagoRequest
        {
            PedidoId = pedido.Id,
            Metodo = PagoMetodo.Efectivo,
            Monto = 800m
        });

        await pagos.AnularAsync(pago.Id);

        var actualizado = await db.Pedidos.FirstAsync(p => p.Id == pedido.Id);
        Assert.Equal(PedidoEstado.Listo, actualizado.Estado);
        Assert.Null(actualizado.EstadoAntesDeCobrado);
    }

    [Fact]
    public async Task Create_Cliente_PropioEnPreparacion_PasaACobrado_RN17()
    {
        var (pagos, _, db, pedido) = await CreateSutWithPedidoClienteAsync(usuarioId: 20);

        await pagos.CreateAsync(
            new CreatePagoRequest
            {
                PedidoId = pedido.Id,
                Metodo = PagoMetodo.Efectivo,
                Monto = pedido.Total
            },
            usuarioId: 20,
            rol: RolesSistema.Cliente);

        var actualizado = await db.Pedidos.FirstAsync(p => p.Id == pedido.Id);
        Assert.Equal(PedidoEstado.Cobrado, actualizado.Estado);
        Assert.Equal(PedidoEstado.EnPreparacion, actualizado.EstadoAntesDeCobrado);
        Assert.Equal(1, await db.Pagos.CountAsync());
    }

    [Fact]
    public async Task Create_Cliente_Parcial_Throws400()
    {
        var (pagos, _, _, pedido) = await CreateSutWithPedidoClienteAsync(usuarioId: 20);

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            pagos.CreateAsync(
                new CreatePagoRequest
                {
                    PedidoId = pedido.Id,
                    Metodo = PagoMetodo.Tarjeta,
                    Monto = 100m
                },
                usuarioId: 20,
                rol: RolesSistema.Cliente));

        Assert.Equal(400, ex.StatusCode);
        Assert.Equal("El cliente debe pagar el saldo completo.", ex.Message);
    }

    [Fact]
    public async Task Create_Cliente_PedidoAjeno_Throws404()
    {
        var (pagos, _, _, pedido) = await CreateSutWithPedidoClienteAsync(usuarioId: 20);

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            pagos.CreateAsync(
                new CreatePagoRequest
                {
                    PedidoId = pedido.Id,
                    Metodo = PagoMetodo.Efectivo,
                    Monto = pedido.Total
                },
                usuarioId: 21,
                rol: RolesSistema.Cliente));

        Assert.Equal(404, ex.StatusCode);
    }

    [Fact]
    public async Task Create_Staff_EnPreparacion_Throws409()
    {
        var (pagos, _, _, pedido) = await CreateSutWithPedidoClienteAsync(usuarioId: 20);

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            pagos.CreateAsync(
                new CreatePagoRequest
                {
                    PedidoId = pedido.Id,
                    Metodo = PagoMetodo.Efectivo,
                    Monto = pedido.Total
                },
                usuarioId: 1,
                rol: RolesSistema.Admin));

        Assert.Equal(409, ex.StatusCode);
        Assert.Contains("Listo o Entregado", ex.Message);
    }

    [Fact]
    public async Task Anular_CobradoEnPreparacion_RestauraEnPreparacion_RN17()
    {
        var (pagos, _, db, pedido) = await CreateSutWithPedidoClienteAsync(usuarioId: 20);
        var pago = await pagos.CreateAsync(
            new CreatePagoRequest
            {
                PedidoId = pedido.Id,
                Metodo = PagoMetodo.Transferencia,
                Monto = pedido.Total
            },
            usuarioId: 20,
            rol: RolesSistema.Cliente);

        await pagos.AnularAsync(pago.Id);

        var actualizado = await db.Pedidos.FirstAsync(p => p.Id == pedido.Id);
        Assert.Equal(PedidoEstado.EnPreparacion, actualizado.Estado);
        Assert.Null(actualizado.EstadoAntesDeCobrado);
    }

    private static async Task<(PagoService Pagos, PedidoService Pedidos, AppDbContext Db, Pedido Pedido)> CreateSutWithPedidoClienteAsync(
        int usuarioId)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        var db = new AppDbContext(options);
        var producto = new Producto
        {
            Nombre = "Empanada",
            Precio = 1000m,
            Categoria = "Entradas",
            Activo = true
        };
        db.Productos.Add(producto);
        await db.SaveChangesAsync();

        var pedidoService = new PedidoService(
            new PedidoRepository(db),
            new ProductoRepository(db),
            new ClienteRepository(db),
            new PromocionRepository(db),
            new UnitOfWork(db));

        var created = await pedidoService.CreateAsync(new CreatePedidoRequest
        {
            Tipo = PedidoTipo.Local,
            Personas = 2,
            Detalles = [new DetallePedidoLineRequest { ProductoId = producto.Id, Cantidad = 1 }]
        }, creadoPorUsuarioId: usuarioId, rol: RolesSistema.Cliente);

        var pedido = await db.Pedidos.FirstAsync(p => p.Id == created.Id);
        var pagoService = new PagoService(
            new PagoRepository(db),
            new CajaRepository(db),
            new PedidoRepository(db),
            pedidoService,
            new ClienteRepository(db),
            NoOpVinculo,
            new UnitOfWork(db));

        return (pagoService, pedidoService, db, pedido);
    }
}
