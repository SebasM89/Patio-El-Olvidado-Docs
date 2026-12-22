using FluentValidation.TestHelper;
using Microsoft.EntityFrameworkCore;
using PatioElOlvidado.Application.Common;
using PatioElOlvidado.Application.DTOs.Pedidos;
using PatioElOlvidado.Application.DTOs.Promociones;
using PatioElOlvidado.Application.Services;
using PatioElOlvidado.Application.Validators;
using PatioElOlvidado.Domain.Entities;
using PatioElOlvidado.Domain.Enums;
using PatioElOlvidado.Infrastructure.Persistence;
using PatioElOlvidado.Infrastructure.Repositories;

namespace PatioElOlvidado.Application.Tests;

public class PromocionServiceTests
{
    private static DateOnly Hoy() => DateOnly.FromDateTime(DateTime.UtcNow);

    private static (PromocionService Service, AppDbContext Db) CreateSut()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        var db = new AppDbContext(options);
        db.Productos.Add(new Producto
        {
            Nombre = "Empanada de carne",
            Precio = 500m,
            Categoria = "Entradas",
            Activo = true
        });
        db.SaveChanges();
        var service = new PromocionService(
            new PromocionRepository(db),
            new ClienteRepository(db),
            new ProductoRepository(db),
            new UnitOfWork(db));
        return (service, db);
    }

    private static CreatePromocionRequest Request(
        string nombre,
        string descripcion,
        DateOnly desde,
        DateOnly hasta,
        string tipo = PromocionTipo.Comida,
        string alcance = PromocionAlcance.Cliente,
        int comprasCada = 1,
        int productoId = 1,
        int[]? productoIds = null) => new()
    {
        Nombre = nombre,
        Descripcion = descripcion,
        Tipo = tipo,
        Alcance = alcance,
        ComprasCada = comprasCada,
        ProductoIds = productoIds?.ToList() ?? [productoId],
        VigenteDesde = desde,
        VigenteHasta = hasta
    };

    private static async Task SeedComprasAsync(
        AppDbContext db,
        int usuarioId,
        int cobradasLocal,
        int cobradasLlevar = 0,
        int otros = 0,
        string otroEstado = PedidoEstado.EnPreparacion,
        int? otroClienteUsuarioId = null,
        int cobradasDeOtro = 0)
    {
        var cliente = new Cliente
        {
            Nombre = "Cliente prueba",
            Telefono = $"tel-{usuarioId}",
            UsuarioId = usuarioId,
            Activo = true
        };
        db.Clientes.Add(cliente);
        await db.SaveChangesAsync();

        void Agregar(int clienteId, string tipo, string estado, int cantidad)
        {
            for (var i = 0; i < cantidad; i++)
            {
                db.Pedidos.Add(new Pedido
                {
                    Tipo = tipo,
                    Estado = estado,
                    Subtotal = 100m,
                    Total = 100m,
                    ClienteId = clienteId,
                    CreadoPorUsuarioId = usuarioId,
                    FechaCreacion = DateTime.UtcNow,
                    VisitaContabilizada = estado == PedidoEstado.Cobrado
                });
            }
        }

        Agregar(cliente.Id, PedidoTipo.Local, PedidoEstado.Cobrado, cobradasLocal);
        Agregar(cliente.Id, PedidoTipo.ParaLlevar, PedidoEstado.Cobrado, cobradasLlevar);
        Agregar(cliente.Id, PedidoTipo.Local, otroEstado, otros);

        if (cobradasDeOtro > 0)
        {
            var otro = new Cliente
            {
                Nombre = "Otra ficha",
                Telefono = $"tel-otro-{usuarioId}",
                UsuarioId = otroClienteUsuarioId,
                Activo = true
            };
            db.Clientes.Add(otro);
            await db.SaveChangesAsync();
            Agregar(otro.Id, PedidoTipo.Local, PedidoEstado.Cobrado, cobradasDeOtro);
        }

        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task AdminCreaVigente_ClienteConCompraLaVe_SinCompraNo()
    {
        var (service, db) = CreateSut();
        var hoy = Hoy();

        var creada = await service.CreateAsync(
            Request("  Almuerzo  ", "  Menú del día  ", hoy, hoy),
            RolesSistema.Admin);

        Assert.True(creada.Activo);
        Assert.Equal("Almuerzo", creada.Nombre);
        Assert.Equal("Menú del día", creada.Descripcion);
        Assert.Equal(PromocionTipo.Comida, creada.Tipo);
        var comida = Assert.Single(creada.Productos);
        Assert.Equal(1, comida.ProductoId);
        Assert.Equal("Empanada de carne", comida.Nombre);
        Assert.Equal(1, creada.ComprasCada);
        Assert.Null(creada.ComprasCompletadas);

        Assert.Empty(await service.ListAsync(new PromocionFilterQuery(), RolesSistema.Cliente, usuarioId: 42));
        Assert.Null(await service.GetByIdAsync(creada.Id, RolesSistema.Cliente, usuarioId: 42));

        await SeedComprasAsync(db, usuarioId: 42, cobradasLocal: 1);

        var lista = await service.ListAsync(
            new PromocionFilterQuery { Q = "no-existe", Activo = false, Vigente = false },
            RolesSistema.Cliente,
            usuarioId: 42);
        var vista = Assert.Single(lista);
        Assert.Equal(creada.Id, vista.Id);
        Assert.Equal(1, vista.ComprasCompletadas);
        Assert.Equal(1, vista.ComprasAlActivar);

        var detalle = await service.GetByIdAsync(creada.Id, RolesSistema.Cliente, usuarioId: 42);
        Assert.NotNull(detalle);
        Assert.Equal(creada.Id, detalle!.Id);
        Assert.Equal(hoy, detalle.VigenteDesde);
        Assert.Equal(hoy, detalle.VigenteHasta);

        var vinculo = await db.ClientePromociones.SingleAsync();
        Assert.Equal(1, vinculo.Ciclos);
        Assert.Equal(1, vinculo.ComprasAlActivar);
    }

    [Fact]
    public async Task Crear_RechazaComidaInexistenteOInactiva()
    {
        var (service, db) = CreateSut();
        var hoy = Hoy();

        var inexistente = await Assert.ThrowsAsync<AppException>(() =>
            service.CreateAsync(Request("X", "Y", hoy, hoy, productoId: 999), RolesSistema.Admin));
        Assert.Equal(404, inexistente.StatusCode);

        var inactiva = new Producto
        {
            Nombre = "Milanesa pausada",
            Precio = 1m,
            Categoria = "Platos",
            Activo = false
        };
        db.Productos.Add(inactiva);
        await db.SaveChangesAsync();

        var sinStock = await Assert.ThrowsAsync<AppException>(() =>
            service.CreateAsync(Request("X", "Y", hoy, hoy, productoId: inactiva.Id), RolesSistema.Admin));
        Assert.Equal(400, sinStock.StatusCode);

        var vacia = await Assert.ThrowsAsync<AppException>(() =>
            service.CreateAsync(Request("X", "Y", hoy, hoy, productoIds: []), RolesSistema.Admin));
        Assert.Equal(400, vacia.StatusCode);

        var repetida = await Assert.ThrowsAsync<AppException>(() =>
            service.CreateAsync(Request("X", "Y", hoy, hoy, productoIds: [1, 1]), RolesSistema.Admin));
        Assert.Equal(400, repetida.StatusCode);
        Assert.Equal(0, await db.Promociones.CountAsync());
    }

    [Fact]
    public async Task Editar_RechazaComidaInactivaYNoPermiteActivar()
    {
        var (service, db) = CreateSut();
        var hoy = Hoy();
        var creada = await service.CreateAsync(
            Request("Agua", "Incluye agua", hoy, hoy),
            RolesSistema.Admin);

        var producto = await db.Productos.SingleAsync(p => p.Id == 1);
        producto.Activo = false;
        await db.SaveChangesAsync();

        var guardar = await Assert.ThrowsAsync<AppException>(() =>
            service.UpdateAsync(creada.Id, new UpdatePromocionRequest
            {
                Nombre = creada.Nombre,
                Descripcion = creada.Descripcion,
                Tipo = creada.Tipo,
                Alcance = creada.Alcance,
                ComprasCada = creada.ComprasCada,
                ProductoIds = [1],
                VigenteDesde = creada.VigenteDesde,
                VigenteHasta = creada.VigenteHasta,
                Activo = true
            }, RolesSistema.Admin));

        Assert.Equal(400, guardar.StatusCode);
        Assert.Equal("Solo podés incluir comida activa del menú.", guardar.Message);

        var lista = await service.ListAsync(
            new PromocionFilterQuery { Activo = true },
            RolesSistema.Admin);
        Assert.DoesNotContain(lista, p => p.Id == creada.Id);
        Assert.False((await db.Promociones.SingleAsync(p => p.Id == creada.Id)).Activo);
    }

    [Fact]
    public async Task Listar_DesactivaPromocionesSinComidaActiva()
    {
        var (service, db) = CreateSut();
        var hoy = Hoy();
        db.Promociones.AddRange(
            new Promocion
            {
                Nombre = "Sin comida",
                Descripcion = "Fila vieja sin producto",
                Tipo = PromocionTipo.Comida,
                Alcance = PromocionAlcance.Cliente,
                ComprasCada = 5,
                VigenteDesde = hoy,
                VigenteHasta = hoy.AddDays(10),
                Activo = true
            },
            new Promocion
            {
                Nombre = "Solo inactiva",
                Descripcion = "La comida ya no está activa",
                Tipo = PromocionTipo.Bebida,
                Alcance = PromocionAlcance.General,
                ComprasCada = 1,
                VigenteDesde = hoy,
                VigenteHasta = hoy.AddDays(10),
                Activo = true,
                Productos = [new PromocionProducto { ProductoId = 1 }]
            });
        var producto = await db.Productos.SingleAsync(p => p.Id == 1);
        producto.Activo = false;
        await db.SaveChangesAsync();

        var activas = await service.ListAsync(
            new PromocionFilterQuery { Activo = true },
            RolesSistema.Admin);
        Assert.Empty(activas);

        var todas = await service.ListAsync(new PromocionFilterQuery(), RolesSistema.Admin);
        Assert.Equal(2, todas.Count);
        Assert.All(todas, p => Assert.False(p.Activo));
        Assert.All(await db.Promociones.ToListAsync(), p => Assert.False(p.Activo));
    }

    [Fact]
    public async Task Crear_AceptaTipoComidaYBebida()
    {
        var (service, _) = CreateSut();
        var hoy = Hoy();

        var creada = await service.CreateAsync(
            Request("Combo", "Las dos", hoy, hoy, PromocionTipo.ComidaYBebida),
            RolesSistema.Admin);

        Assert.Equal(PromocionTipo.ComidaYBebida, creada.Tipo);
    }

    [Fact]
    public async Task Cliente_VeGeneralSinCompras_NoMaterializaNiOcultaLaDelCliente()
    {
        var (service, db) = CreateSut();
        var hoy = Hoy();

        var general = await service.CreateAsync(
            Request("Cortesía", "Para todos", hoy, hoy, alcance: PromocionAlcance.General),
            RolesSistema.Admin);
        var delCliente = await service.CreateAsync(
            Request("Cada cinco", "Solo múltiplo", hoy, hoy, comprasCada: 5),
            RolesSistema.Admin);

        var lista = await service.ListAsync(new PromocionFilterQuery(), RolesSistema.Cliente, usuarioId: 99);
        var vista = Assert.Single(lista);
        Assert.Equal(general.Id, vista.Id);
        Assert.Equal(PromocionAlcance.General, vista.Alcance);
        Assert.Null(vista.ComprasAlActivar);
        Assert.DoesNotContain(lista, p => p.Id == delCliente.Id);
        Assert.Empty(db.ClientePromociones);
        Assert.False(vista.YaReclamada);
    }

    [Fact]
    public async Task Cliente_TrasPedidoConPromocion_MarcaYaReclamada()
    {
        var (service, db) = CreateSut();
        var hoy = Hoy();
        var general = await service.CreateAsync(
            Request("Cortesía", "Para todos", hoy, hoy, alcance: PromocionAlcance.General),
            RolesSistema.Admin);

        await SeedComprasAsync(db, usuarioId: 11, cobradasLocal: 0);
        var cliente = await db.Clientes.SingleAsync(c => c.UsuarioId == 11);
        db.Pedidos.Add(new Pedido
        {
            Tipo = PedidoTipo.ParaLlevar,
            Estado = PedidoEstado.EnPreparacion,
            Subtotal = 500m,
            Total = 250m,
            ClienteId = cliente.Id,
            PromocionId = general.Id,
            CreadoPorUsuarioId = 11,
            FechaCreacion = DateTime.UtcNow
        });
        await db.SaveChangesAsync();

        var lista = await service.ListAsync(new PromocionFilterQuery(), RolesSistema.Cliente, usuarioId: 11);
        var vista = Assert.Single(lista);
        Assert.Equal(general.Id, vista.Id);
        Assert.True(vista.YaReclamada);

        var detalle = await service.GetByIdAsync(general.Id, RolesSistema.Cliente, usuarioId: 11);
        Assert.NotNull(detalle);
        Assert.True(detalle.YaReclamada);
    }

    [Fact]
    public async Task Cliente_PedidoCanceladoConPromocion_LiberaYaReclamada()
    {
        var (service, db) = CreateSut();
        var hoy = Hoy();
        var general = await service.CreateAsync(
            Request("Cortesía", "Para todos", hoy, hoy, alcance: PromocionAlcance.General),
            RolesSistema.Admin);

        await SeedComprasAsync(db, usuarioId: 11, cobradasLocal: 0);
        var cliente = await db.Clientes.SingleAsync(c => c.UsuarioId == 11);
        db.Pedidos.Add(new Pedido
        {
            Tipo = PedidoTipo.ParaLlevar,
            Estado = PedidoEstado.Cancelado,
            Subtotal = 500m,
            Total = 250m,
            ClienteId = cliente.Id,
            PromocionId = general.Id,
            CreadoPorUsuarioId = 11,
            FechaCreacion = DateTime.UtcNow
        });
        await db.SaveChangesAsync();

        var lista = await service.ListAsync(new PromocionFilterQuery(), RolesSistema.Cliente, usuarioId: 11);
        Assert.False(Assert.Single(lista).YaReclamada);
        Assert.False((await service.GetByIdAsync(general.Id, RolesSistema.Cliente, usuarioId: 11))!.YaReclamada);
    }

    [Theory]
    [InlineData(PedidoEstado.Listo)]
    [InlineData(PedidoEstado.Entregado)]
    [InlineData(PedidoEstado.Cobrado)]
    public async Task Cliente_PedidoVigenteConPromocion_MarcaYaReclamada(string estado)
    {
        var (service, db) = CreateSut();
        var hoy = Hoy();
        var general = await service.CreateAsync(
            Request("Cortesía", "Para todos", hoy, hoy, alcance: PromocionAlcance.General),
            RolesSistema.Admin);

        await SeedComprasAsync(db, usuarioId: 11, cobradasLocal: 0);
        var cliente = await db.Clientes.SingleAsync(c => c.UsuarioId == 11);
        db.Pedidos.Add(new Pedido
        {
            Tipo = PedidoTipo.ParaLlevar,
            Estado = estado,
            Subtotal = 500m,
            Total = 250m,
            ClienteId = cliente.Id,
            PromocionId = general.Id,
            CreadoPorUsuarioId = 11,
            FechaCreacion = DateTime.UtcNow
        });
        await db.SaveChangesAsync();

        var lista = await service.ListAsync(new PromocionFilterQuery(), RolesSistema.Cliente, usuarioId: 11);
        Assert.True(Assert.Single(lista).YaReclamada);
        Assert.True((await service.GetByIdAsync(general.Id, RolesSistema.Cliente, usuarioId: 11))!.YaReclamada);
    }

    [Fact]
    public async Task Cliente_StaffAnotoPromocionEnPedidoDeMenu_NoMarcaYaReclamada()
    {
        var (service, db) = CreateSut();
        var hoy = Hoy();
        var general = await service.CreateAsync(
            Request("Cortesía", "Para todos", hoy, hoy, alcance: PromocionAlcance.General),
            RolesSistema.Admin);

        await SeedComprasAsync(db, usuarioId: 11, cobradasLocal: 0);
        var cliente = await db.Clientes.SingleAsync(c => c.UsuarioId == 11);
        db.Pedidos.Add(new Pedido
        {
            Tipo = PedidoTipo.Local,
            Estado = PedidoEstado.EnPreparacion,
            Subtotal = 500m,
            Total = 500m,
            ClienteId = cliente.Id,
            PromocionId = general.Id,
            Personas = 2,
            CreadoPorUsuarioId = 7,
            FechaCreacion = DateTime.UtcNow
        });
        await db.SaveChangesAsync();

        var lista = await service.ListAsync(new PromocionFilterQuery(), RolesSistema.Cliente, usuarioId: 11);
        Assert.False(Assert.Single(lista).YaReclamada);
        Assert.False((await service.GetByIdAsync(general.Id, RolesSistema.Cliente, usuarioId: 11))!.YaReclamada);
    }

    [Fact]
    public async Task CrearYEditar_AceptaVariasComidasYReemplazaElConjunto()
    {
        var (service, db) = CreateSut();
        var hoy = Hoy();
        var flan = new Producto
        {
            Nombre = "Flan casero",
            Precio = 800m,
            Categoria = "Postres",
            Activo = true
        };
        db.Productos.Add(flan);
        await db.SaveChangesAsync();

        var creada = await service.CreateAsync(
            Request("Combo", "Empanada y flan", hoy, hoy, productoIds: [1, flan.Id]),
            RolesSistema.Admin);

        Assert.Equal(["Empanada de carne", "Flan casero"], creada.Productos.Select(p => p.Nombre).ToArray());

        var editada = await service.UpdateAsync(creada.Id, new UpdatePromocionRequest
        {
            Nombre = creada.Nombre,
            Descripcion = creada.Descripcion,
            Tipo = creada.Tipo,
            ComprasCada = creada.ComprasCada,
            ProductoIds = [flan.Id],
            VigenteDesde = creada.VigenteDesde,
            VigenteHasta = creada.VigenteHasta,
            Activo = true
        }, RolesSistema.Admin);

        var queda = Assert.Single(editada.Productos);
        Assert.Equal(flan.Id, queda.ProductoId);
        Assert.Equal(1, await db.PromocionProductos.CountAsync());

        var sinComida = await Assert.ThrowsAsync<AppException>(() =>
            service.UpdateAsync(creada.Id, new UpdatePromocionRequest
            {
                Nombre = creada.Nombre,
                Descripcion = creada.Descripcion,
                Tipo = creada.Tipo,
                ComprasCada = creada.ComprasCada,
                ProductoIds = [],
                VigenteDesde = creada.VigenteDesde,
                VigenteHasta = creada.VigenteHasta,
                Activo = true
            }, RolesSistema.Admin));
        Assert.Equal(400, sinComida.StatusCode);
        Assert.Equal("Elegí al menos una comida activa del menú.", sinComida.Message);
        Assert.Equal(1, await db.PromocionProductos.CountAsync());
    }

    [Fact]
    public async Task Cliente_NoVeInactivasNiFueraDeVigencia_DetalleNull()
    {
        var (service, db) = CreateSut();
        var hoy = Hoy();

        var inactiva = await service.CreateAsync(
            Request("Pausa", "Cubierta pero inactiva", hoy.AddDays(-1), hoy.AddDays(1)),
            RolesSistema.Admin);
        await service.UpdateAsync(inactiva.Id, new UpdatePromocionRequest
        {
            Nombre = inactiva.Nombre,
            Descripcion = inactiva.Descripcion,
            Tipo = inactiva.Tipo,
            ComprasCada = inactiva.ComprasCada,
            ProductoIds = inactiva.Productos.Select(p => p.ProductoId).ToList(),
            VigenteDesde = inactiva.VigenteDesde,
            VigenteHasta = inactiva.VigenteHasta,
            Activo = false
        }, RolesSistema.Admin);

        var pasada = await service.CreateAsync(
            Request("Ayer", "Ya terminó", hoy.AddDays(-5), hoy.AddDays(-1)),
            RolesSistema.Admin);
        var futura = await service.CreateAsync(
            Request("Mañana", "Todavía no", hoy.AddDays(1), hoy.AddDays(5)),
            RolesSistema.Admin);

        await SeedComprasAsync(db, usuarioId: 7, cobradasLocal: 1);

        var lista = await service.ListAsync(new PromocionFilterQuery(), RolesSistema.Cliente, usuarioId: 7);
        Assert.Empty(lista);

        Assert.Null(await service.GetByIdAsync(inactiva.Id, RolesSistema.Cliente, usuarioId: 7));
        Assert.Null(await service.GetByIdAsync(pasada.Id, RolesSistema.Cliente, usuarioId: 7));
        Assert.Null(await service.GetByIdAsync(futura.Id, RolesSistema.Cliente, usuarioId: 7));

        Assert.False((await service.GetByIdAsync(inactiva.Id, RolesSistema.Admin))!.Activo);
        Assert.NotNull(await service.GetByIdAsync(pasada.Id, RolesSistema.Admin));
        Assert.NotNull(await service.GetByIdAsync(futura.Id, RolesSistema.Admin));
    }

    [Fact]
    public async Task Admin_FiltraTextoActivoYVigente()
    {
        var (service, _) = CreateSut();
        var hoy = Hoy();

        var vigente = await service.CreateAsync(
            Request("Hoy", "Incluye la palabra horno", hoy, hoy.AddDays(2)),
            RolesSistema.Admin);
        var pasada = await service.CreateAsync(
            Request("Antigua", "Sin esa palabra", hoy.AddDays(-4), hoy.AddDays(-1)),
            RolesSistema.Admin);
        var inactiva = await service.CreateAsync(
            Request("Baja", "Otra cosa", hoy, hoy),
            RolesSistema.Admin);
        await service.DeleteAsync(inactiva.Id, RolesSistema.Admin);

        var porTexto = await service.ListAsync(
            new PromocionFilterQuery { Q = "horno" },
            RolesSistema.Admin);
        Assert.Equal(vigente.Id, Assert.Single(porTexto).Id);

        var porNombre = await service.ListAsync(
            new PromocionFilterQuery { Q = "Antigua" },
            RolesSistema.Admin);
        Assert.Equal(pasada.Id, Assert.Single(porNombre).Id);

        var soloActivas = await service.ListAsync(
            new PromocionFilterQuery { Activo = true },
            RolesSistema.Admin);
        Assert.Contains(soloActivas, p => p.Id == vigente.Id);
        Assert.DoesNotContain(soloActivas, p => p.Id == inactiva.Id);

        var soloInactivas = await service.ListAsync(
            new PromocionFilterQuery { Activo = false },
            RolesSistema.Admin);
        Assert.Equal(inactiva.Id, Assert.Single(soloInactivas).Id);

        var vigentes = await service.ListAsync(
            new PromocionFilterQuery { Vigente = true },
            RolesSistema.Admin);
        Assert.Contains(vigentes, p => p.Id == vigente.Id);
        Assert.Contains(vigentes, p => p.Id == inactiva.Id);
        Assert.DoesNotContain(vigentes, p => p.Id == pasada.Id);

        var noVigentes = await service.ListAsync(
            new PromocionFilterQuery { Vigente = false },
            RolesSistema.Admin);
        Assert.Contains(noVigentes, p => p.Id == pasada.Id);
        Assert.DoesNotContain(noVigentes, p => p.Id == vigente.Id);
        Assert.DoesNotContain(noVigentes, p => p.Id == inactiva.Id);

        var inactivasQueCubrenHoy = await service.ListAsync(
            new PromocionFilterQuery { Activo = false, Vigente = true },
            RolesSistema.Admin);
        Assert.Equal(inactiva.Id, Assert.Single(inactivasQueCubrenHoy).Id);
    }

    [Fact]
    public async Task Empleado_Fallback403()
    {
        var (service, _) = CreateSut();
        var hoy = Hoy();
        var creada = await service.CreateAsync(
            Request("Aviso", "Texto", hoy, hoy),
            RolesSistema.Admin);
        var update = new UpdatePromocionRequest
        {
            Nombre = "Aviso",
            Descripcion = "Texto",
            VigenteDesde = hoy,
            VigenteHasta = hoy,
            Activo = true
        };

        Assert.Equal(403, (await Assert.ThrowsAsync<AppException>(() =>
            service.ListAsync(new PromocionFilterQuery(), RolesSistema.Empleado))).StatusCode);
        Assert.Equal(403, (await Assert.ThrowsAsync<AppException>(() =>
            service.GetByIdAsync(creada.Id, RolesSistema.Empleado))).StatusCode);
        Assert.Equal(403, (await Assert.ThrowsAsync<AppException>(() =>
            service.CreateAsync(Request("Otra", "Texto", hoy, hoy), RolesSistema.Empleado))).StatusCode);
        Assert.Equal(403, (await Assert.ThrowsAsync<AppException>(() =>
            service.UpdateAsync(creada.Id, update, RolesSistema.Empleado))).StatusCode);
        Assert.Equal(403, (await Assert.ThrowsAsync<AppException>(() =>
            service.DeleteAsync(creada.Id, RolesSistema.Empleado))).StatusCode);
    }

    [Fact]
    public async Task Cliente_Mutaciones403()
    {
        var (service, _) = CreateSut();
        var hoy = Hoy();
        var creada = await service.CreateAsync(
            Request("Aviso", "Texto", hoy, hoy),
            RolesSistema.Admin);
        var update = new UpdatePromocionRequest
        {
            Nombre = "Aviso",
            Descripcion = "Texto",
            VigenteDesde = hoy,
            VigenteHasta = hoy,
            Activo = true
        };

        Assert.Equal(403, (await Assert.ThrowsAsync<AppException>(() =>
            service.CreateAsync(Request("Otra", "Texto", hoy, hoy), RolesSistema.Cliente))).StatusCode);
        Assert.Equal(403, (await Assert.ThrowsAsync<AppException>(() =>
            service.UpdateAsync(creada.Id, update, RolesSistema.Cliente))).StatusCode);
        Assert.Equal(403, (await Assert.ThrowsAsync<AppException>(() =>
            service.DeleteAsync(creada.Id, RolesSistema.Cliente))).StatusCode);
    }

    [Fact]
    public async Task VigenciaInvertidaYTextosVaciosOLargos_400()
    {
        var (service, db) = CreateSut();
        var hoy = Hoy();

        var invertida = await Assert.ThrowsAsync<AppException>(() =>
            service.CreateAsync(
                Request("Ok", "Ok", hoy, hoy.AddDays(-1)),
                RolesSistema.Admin));
        Assert.Equal(400, invertida.StatusCode);

        var vacio = await Assert.ThrowsAsync<AppException>(() =>
            service.CreateAsync(Request("   ", "   ", hoy, hoy), RolesSistema.Admin));
        Assert.Equal(400, vacio.StatusCode);

        var largo = await Assert.ThrowsAsync<AppException>(() =>
            service.CreateAsync(
                Request(new string('n', 101), new string('d', 501), hoy, hoy),
                RolesSistema.Admin));
        Assert.Equal(400, largo.StatusCode);

        var creada = await service.CreateAsync(Request("Ok", "Ok", hoy, hoy), RolesSistema.Admin);
        var updateInvertida = await Assert.ThrowsAsync<AppException>(() =>
            service.UpdateAsync(creada.Id, new UpdatePromocionRequest
            {
                Nombre = "Ok",
                Descripcion = "Ok",
                Tipo = PromocionTipo.Comida,
                ComprasCada = 1,
                ProductoIds = [1],
                VigenteDesde = hoy,
                VigenteHasta = hoy.AddDays(-1),
                Activo = true
            }, RolesSistema.Admin));
        Assert.Equal(400, updateInvertida.StatusCode);
        Assert.Equal(1, await db.Promociones.CountAsync());
    }

    [Fact]
    public void Validadores_RechazanVigenciaInvertidaYTextosVaciosOLargos()
    {
        var hoy = Hoy();
        var create = new CreatePromocionRequestValidator();
        var update = new UpdatePromocionRequestValidator();

        var invertida = create.TestValidate(Request("Ok", "Ok", hoy, hoy.AddDays(-1)));
        invertida.ShouldHaveValidationErrorFor(x => x.VigenteHasta);

        var vacio = create.TestValidate(Request(" ", "", hoy, hoy));
        vacio.ShouldHaveValidationErrorFor(x => x.Nombre);
        vacio.ShouldHaveValidationErrorFor(x => x.Descripcion);

        var largo = create.TestValidate(Request(new string('n', 101), new string('d', 501), hoy, hoy));
        largo.ShouldHaveValidationErrorFor(x => x.Nombre);
        largo.ShouldHaveValidationErrorFor(x => x.Descripcion);

        var updateLargo = update.TestValidate(new UpdatePromocionRequest
        {
            Nombre = new string('n', 101),
            Descripcion = "",
            Tipo = PromocionTipo.Comida,
            ComprasCada = 1,
            ProductoIds = [1],
            VigenteDesde = hoy,
            VigenteHasta = hoy.AddDays(-2),
            Activo = true
        });
        updateLargo.ShouldHaveValidationErrorFor(x => x.Nombre);
        updateLargo.ShouldHaveValidationErrorFor(x => x.Descripcion);
        updateLargo.ShouldHaveValidationErrorFor(x => x.VigenteHasta);
    }

    [Fact]
    public async Task BajaLogica_ClienteNoLaVe_AdminLaVeInactiva_SegundaBajaIdempotente()
    {
        var (service, db) = CreateSut();
        var hoy = Hoy();
        var creada = await service.CreateAsync(
            Request("Combo", "Dos platos", hoy.AddDays(-1), hoy.AddDays(1)),
            RolesSistema.Admin);

        await SeedComprasAsync(db, usuarioId: 3, cobradasLocal: 1);

        await service.DeleteAsync(creada.Id, RolesSistema.Admin);
        await service.DeleteAsync(creada.Id, RolesSistema.Admin);

        var guardada = await db.Promociones.SingleAsync();
        Assert.False(guardada.Activo);

        var admin = await service.GetByIdAsync(creada.Id, RolesSistema.Admin);
        Assert.NotNull(admin);
        Assert.False(admin!.Activo);

        Assert.Empty(await service.ListAsync(new PromocionFilterQuery(), RolesSistema.Cliente, usuarioId: 3));
        Assert.Null(await service.GetByIdAsync(creada.Id, RolesSistema.Cliente, usuarioId: 3));

        var missing = await Assert.ThrowsAsync<AppException>(() =>
            service.DeleteAsync(9999, RolesSistema.Admin));
        Assert.Equal(404, missing.StatusCode);
    }

    [Fact]
    public async Task Promocion_NoAlteraTotalNiVisitas_RN05()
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
            Nombre = "Fiel",
            Telefono = "123",
            Visitas = 4,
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
        var promociones = new PromocionService(
            new PromocionRepository(db),
            new ClienteRepository(db),
            new ProductoRepository(db),
            new UnitOfWork(db));
        var hoy = Hoy();

        var pedido = await pedidos.CreateAsync(new CreatePedidoRequest
        {
            Tipo = PedidoTipo.Local,
            Personas = 2,
            ClienteId = cliente.Id,
            Detalles = [new DetallePedidoLineRequest { ProductoId = producto.Id, Cantidad = 2 }]
        }, creadoPorUsuarioId: 1);

        Assert.Equal(2000m, pedido.Subtotal);
        Assert.Equal(pedido.Subtotal * 0.9m, pedido.Total);

        var visitas = (await db.Clientes.SingleAsync()).Visitas;
        var total = (await db.Pedidos.SingleAsync()).Total;
        Assert.Equal(4, visitas);
        Assert.Equal(1800m, total);

        var creada = await promociones.CreateAsync(
            Request("No toca el pedido", "Aviso", hoy, hoy),
            RolesSistema.Admin);
        await promociones.DeleteAsync(creada.Id, RolesSistema.Admin);

        Assert.Equal(total, (await db.Pedidos.SingleAsync()).Total);
        Assert.Equal(visitas, (await db.Clientes.SingleAsync()).Visitas);
    }

    [Fact]
    public async Task Cliente_VeSoloEnElMultiplo_LocalYParaLlevar_NoOtrosEstadosNiOtraFicha()
    {
        var (service, db) = CreateSut();
        var hoy = Hoy();
        var comida = await service.CreateAsync(
            Request("Comida", "Cada cinco", hoy, hoy, PromocionTipo.Comida, comprasCada: 5),
            RolesSistema.Admin);
        var picada = await service.CreateAsync(
            Request("Picada", "Cada tres", hoy, hoy, PromocionTipo.Picada, comprasCada: 3),
            RolesSistema.Admin);

        await SeedComprasAsync(
            db,
            usuarioId: 8,
            cobradasLocal: 3,
            cobradasLlevar: 2,
            otros: 4,
            otroEstado: PedidoEstado.Listo,
            otroClienteUsuarioId: 9,
            cobradasDeOtro: 5);
        db.Pedidos.Add(new Pedido
        {
            Tipo = PedidoTipo.ParaLlevar,
            Estado = PedidoEstado.Entregado,
            Subtotal = 50m,
            Total = 50m,
            ClienteId = (await db.Clientes.FirstAsync(c => c.UsuarioId == 8)).Id,
            CreadoPorUsuarioId = 8,
            FechaCreacion = DateTime.UtcNow
        });
        db.Pedidos.Add(new Pedido
        {
            Tipo = PedidoTipo.Local,
            Estado = PedidoEstado.Cancelado,
            Subtotal = 50m,
            Total = 50m,
            ClienteId = (await db.Clientes.FirstAsync(c => c.UsuarioId == 8)).Id,
            CreadoPorUsuarioId = 8,
            FechaCreacion = DateTime.UtcNow
        });
        await db.SaveChangesAsync();

        var enCinco = await service.ListAsync(new PromocionFilterQuery(), RolesSistema.Cliente, usuarioId: 8);
        var soloComida = Assert.Single(enCinco);
        Assert.Equal(comida.Id, soloComida.Id);
        Assert.Equal(5, soloComida.ComprasCompletadas);
        Assert.Equal(5, soloComida.ComprasAlActivar);
        Assert.Equal(5, (await db.ClientePromociones.SingleAsync()).ComprasAlActivar);

        db.Pedidos.Add(new Pedido
        {
            Tipo = PedidoTipo.ParaLlevar,
            Estado = PedidoEstado.Cobrado,
            Subtotal = 80m,
            Total = 80m,
            ClienteId = (await db.Clientes.FirstAsync(c => c.UsuarioId == 8)).Id,
            CreadoPorUsuarioId = 8,
            FechaCreacion = DateTime.UtcNow,
            VisitaContabilizada = true
        });
        await db.SaveChangesAsync();

        var enSeis = await service.ListAsync(new PromocionFilterQuery(), RolesSistema.Cliente, usuarioId: 8);
        var soloPicada = Assert.Single(enSeis);
        Assert.Equal(picada.Id, soloPicada.Id);
        Assert.Equal(6, soloPicada.ComprasCompletadas);
        Assert.Null(await service.GetByIdAsync(comida.Id, RolesSistema.Cliente, usuarioId: 8));
        var comidaVinculo = await db.ClientePromociones.SingleAsync(v => v.PromocionId == comida.Id);
        Assert.Equal(5, comidaVinculo.ComprasAlActivar);
        Assert.Equal(1, comidaVinculo.Ciclos);

        for (var i = 0; i < 4; i++)
        {
            db.Pedidos.Add(new Pedido
            {
                Tipo = PedidoTipo.Local,
                Estado = PedidoEstado.Cobrado,
                Subtotal = 10m,
                Total = 10m,
                ClienteId = comidaVinculo.ClienteId,
                CreadoPorUsuarioId = 8,
                FechaCreacion = DateTime.UtcNow,
                VisitaContabilizada = true
            });
        }
        await db.SaveChangesAsync();

        var enDiez = await service.ListAsync(new PromocionFilterQuery(), RolesSistema.Cliente, usuarioId: 8);
        var vista = Assert.Single(enDiez);
        Assert.Equal(comida.Id, vista.Id);
        Assert.Equal(10, vista.ComprasCompletadas);
        var actualizado = await db.ClientePromociones.SingleAsync(v => v.PromocionId == comida.Id);
        Assert.Equal(10, actualizado.ComprasAlActivar);
        Assert.Equal(2, actualizado.Ciclos);
        var picadaVinculo = await db.ClientePromociones.SingleAsync(v => v.PromocionId == picada.Id);
        Assert.Equal(6, picadaVinculo.ComprasAlActivar);

        var delOtro = await service.ListAsync(new PromocionFilterQuery(), RolesSistema.Cliente, usuarioId: 9);
        Assert.Contains(delOtro, p => p.Id == comida.Id && p.ComprasCompletadas == 5);
        Assert.Empty(await service.ListAsync(new PromocionFilterQuery(), RolesSistema.Cliente, usuarioId: 99));
    }

    [Fact]
    public async Task TipoInvalidoYComprasCadaMenorAUno_400()
    {
        var (service, db) = CreateSut();
        var hoy = Hoy();

        var tipo = await Assert.ThrowsAsync<AppException>(() =>
            service.CreateAsync(Request("Ok", "Ok", hoy, hoy, tipo: "Postre"), RolesSistema.Admin));
        Assert.Equal(400, tipo.StatusCode);

        var compras = await Assert.ThrowsAsync<AppException>(() =>
            service.CreateAsync(Request("Ok", "Ok", hoy, hoy, comprasCada: 0), RolesSistema.Admin));
        Assert.Equal(400, compras.StatusCode);
        Assert.Equal(0, await db.Promociones.CountAsync());

        var create = new CreatePromocionRequestValidator();
        var invalido = create.TestValidate(Request("Ok", "Ok", hoy, hoy, tipo: "comida", comprasCada: 0));
        invalido.ShouldHaveValidationErrorFor(x => x.Tipo);
        invalido.ShouldHaveValidationErrorFor(x => x.ComprasCada);
        create.TestValidate(Request("Ok", "Ok", hoy, hoy, productoIds: []))
            .ShouldHaveValidationErrorFor(x => x.ProductoIds);

        var update = new UpdatePromocionRequestValidator();
        update.TestValidate(new UpdatePromocionRequest
        {
            Nombre = "Ok",
            Descripcion = "Ok",
            Tipo = PromocionTipo.Comida,
            ComprasCada = 1,
            ProductoIds = [],
            VigenteDesde = hoy,
            VigenteHasta = hoy,
            Activo = true
        }).ShouldHaveValidationErrorFor(x => x.ProductoIds);
    }

    [Fact]
    public async Task List_Admin_ActivoTrue_IncluyePromoTrasReactivarProducto_RN13()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        var db = new AppDbContext(options);
        var productoService = new ProductoService(
            new ProductoRepository(db),
            new PromocionRepository(db),
            new UnitOfWork(db));
        var promocionService = new PromocionService(
            new PromocionRepository(db),
            new ClienteRepository(db),
            new ProductoRepository(db),
            new UnitOfWork(db));

        var hoy = Hoy();
        var producto = await productoService.CreateAsync(new Application.DTOs.Productos.CreateProductoRequest
        {
            Nombre = "Gaseosa",
            Precio = 1200m,
            Categoria = "Bebidas"
        });
        var promo = await promocionService.CreateAsync(
            Request("Promo gaseosa", "Cortesía", hoy, hoy.AddYears(1), productoId: producto.Id),
            RolesSistema.Admin);

        await productoService.UpdateAsync(producto.Id, new Application.DTOs.Productos.UpdateProductoRequest
        {
            Nombre = producto.Nombre,
            Precio = producto.Precio,
            Categoria = producto.Categoria,
            Activo = false
        });
        await productoService.UpdateAsync(producto.Id, new Application.DTOs.Productos.UpdateProductoRequest
        {
            Nombre = producto.Nombre,
            Precio = producto.Precio,
            Categoria = producto.Categoria,
            Activo = true
        });

        var activas = await promocionService.ListAsync(
            new PromocionFilterQuery { Activo = true },
            RolesSistema.Admin);

        Assert.Contains(activas, p => p.Id == promo.Id && p.Activo);
    }
}
