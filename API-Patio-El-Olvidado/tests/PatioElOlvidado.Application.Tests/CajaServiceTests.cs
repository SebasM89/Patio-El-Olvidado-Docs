using System.Text;
using Microsoft.EntityFrameworkCore;
using PatioElOlvidado.Application.Services;
using PatioElOlvidado.Domain.Entities;
using PatioElOlvidado.Domain.Enums;
using PatioElOlvidado.Infrastructure.Export;
using PatioElOlvidado.Infrastructure.Persistence;
using PatioElOlvidado.Infrastructure.Repositories;

namespace PatioElOlvidado.Application.Tests;

public class CajaServiceTests
{
    private static (CajaService Sut, AppDbContext Db) CreateSut()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        var db = new AppDbContext(options);
        var sut = new CajaService(
            new CajaRepository(db),
            new PedidoRepository(db),
            new QuestPdfCajaExporter(),
            new CsvHelperCajaExporter());
        return (sut, db);
    }

    [Fact]
    public async Task GetByFecha_SinFila_DevuelveCerosYListasVacias()
    {
        var (sut, _) = CreateSut();
        var fecha = new DateOnly(2026, 1, 15);

        var dto = await sut.GetByFechaAsync(fecha);

        Assert.Equal(fecha, dto.Fecha);
        Assert.Equal(0m, dto.TotalEfectivo);
        Assert.Equal(0m, dto.TotalTarjeta);
        Assert.Equal(0m, dto.TotalTransferencia);
        Assert.Equal(0m, dto.Total);
        Assert.NotNull(dto.Productos);
        Assert.NotNull(dto.Ventas);
        Assert.Empty(dto.Productos);
        Assert.Empty(dto.Ventas);
    }

    [Fact]
    public async Task GetByFecha_ConDatos_DevuelveTotales()
    {
        var (sut, db) = CreateSut();
        var fecha = new DateOnly(2026, 3, 10);
        db.Cajas.Add(new Caja
        {
            Fecha = fecha,
            TotalEfectivo = 100.50m,
            TotalTarjeta = 200m,
            TotalTransferencia = 50.25m
        });
        await db.SaveChangesAsync();

        var dto = await sut.GetByFechaAsync(fecha);

        Assert.Equal(100.50m, dto.TotalEfectivo);
        Assert.Equal(200m, dto.TotalTarjeta);
        Assert.Equal(50.25m, dto.TotalTransferencia);
        Assert.Equal(350.75m, dto.Total);
        Assert.Empty(dto.Productos);
        Assert.Empty(dto.Ventas);
    }

    [Fact]
    public async Task GetByFecha_Null_UsaHoyUtc()
    {
        var (sut, db) = CreateSut();
        var hoy = DateOnly.FromDateTime(DateTime.UtcNow);
        db.Cajas.Add(new Caja
        {
            Fecha = hoy,
            TotalEfectivo = 10m,
            TotalTarjeta = 0,
            TotalTransferencia = 0
        });
        await db.SaveChangesAsync();

        var dto = await sut.GetByFechaAsync(null);
        var hoyDto = await sut.GetCajaHoyAsync();

        Assert.Equal(hoy, dto.Fecha);
        Assert.Equal(10m, dto.TotalEfectivo);
        Assert.Equal(dto.Fecha, hoyDto.Fecha);
        Assert.Equal(dto.TotalEfectivo, hoyDto.TotalEfectivo);
        Assert.Empty(dto.Productos);
        Assert.Empty(hoyDto.Ventas);
    }

    [Fact]
    public async Task GetByFecha_SinFila_ListasDesdeCobrados()
    {
        var (sut, db) = CreateSut();
        var fecha = new DateOnly(2026, 4, 2);
        var otraFecha = new DateOnly(2026, 4, 1);
        var (cajaOtraId, usuarioId) = await SeedCajaYUsuarioAsync(db, otraFecha);
        var producto = await AddProductoAsync(db, "Flan", 800m);
        var pedido = await AddPedidoConDetalleAsync(
            db, usuarioId, PedidoEstado.Cobrado, PedidoTipo.ParaLlevar,
            new DateTime(2026, 4, 2, 10, 0, 0, DateTimeKind.Utc),
            mesaId: null,
            (producto, 2, 800m));
        db.Pagos.Add(new Pago
        {
            PedidoId = pedido.Id,
            Metodo = PagoMetodo.Efectivo,
            Estado = PagoEstado.Completado,
            Monto = 1600m,
            FechaPago = new DateTime(2026, 4, 2, 15, 0, 0, DateTimeKind.Utc),
            CajaId = cajaOtraId
        });
        await db.SaveChangesAsync();

        var dto = await sut.GetByFechaAsync(fecha);

        Assert.Equal(0m, dto.Total);
        Assert.Single(dto.Productos);
        Assert.Equal("Flan", dto.Productos[0].Nombre);
        Assert.Equal(2, dto.Productos[0].CantidadVendida);
        Assert.Single(dto.Ventas);
        Assert.Equal(pedido.Id, dto.Ventas[0].PedidoId);
        Assert.Null(dto.Ventas[0].MesaNumero);
    }

    [Fact]
    public async Task GetByFecha_Listado_SoloCobrados_OrdenYParcialFuera_RN08()
    {
        var (sut, db) = CreateSut();
        var dia = new DateOnly(2026, 9, 10);
        var (cajaId, usuarioId) = await SeedCajaYUsuarioAsync(db, dia);
        db.Cajas.Single().TotalEfectivo = 1000m;
        await db.SaveChangesAsync();

        var milanesa = await AddProductoAsync(db, "Milanesa", 2000m);
        var empanada = await AddProductoAsync(db, "Empanada", 500m, activo: false);
        var agua = await AddProductoAsync(db, "Agua", 300m);
        var mesa = await AddMesaAsync(db, 3);

        var cobrado = await AddPedidoConDetalleAsync(
            db, usuarioId, PedidoEstado.Cobrado, PedidoTipo.Local,
            new DateTime(2026, 8, 1, 12, 0, 0, DateTimeKind.Utc),
            mesa.Id,
            (milanesa, 2, 2000m),
            (empanada, 5, 500m));
        db.Pagos.Add(new Pago
        {
            PedidoId = cobrado.Id,
            Metodo = PagoMetodo.Efectivo,
            Estado = PagoEstado.Completado,
            Monto = 6500m,
            FechaPago = new DateTime(2026, 9, 10, 18, 0, 0, DateTimeKind.Utc),
            CajaId = cajaId
        });

        var cobradoAgua = await AddPedidoConDetalleAsync(
            db, usuarioId, PedidoEstado.Cobrado, PedidoTipo.ParaLlevar,
            new DateTime(2026, 9, 10, 10, 0, 0, DateTimeKind.Utc),
            mesaId: null,
            (agua, 3, 300m));
        db.Pagos.Add(new Pago
        {
            PedidoId = cobradoAgua.Id,
            Metodo = PagoMetodo.Tarjeta,
            Estado = PagoEstado.Completado,
            Monto = 900m,
            FechaPago = new DateTime(2026, 9, 10, 19, 0, 0, DateTimeKind.Utc),
            CajaId = cajaId
        });

        var parcial = await AddPedidoConDetalleAsync(
            db, usuarioId, PedidoEstado.Listo, PedidoTipo.Local,
            new DateTime(2026, 9, 10, 11, 0, 0, DateTimeKind.Utc),
            mesa.Id,
            (milanesa, 10, 2000m));
        db.Pagos.Add(new Pago
        {
            PedidoId = parcial.Id,
            Metodo = PagoMetodo.Efectivo,
            Estado = PagoEstado.Completado,
            Monto = 1000m,
            FechaPago = new DateTime(2026, 9, 10, 12, 0, 0, DateTimeKind.Utc),
            CajaId = cajaId
        });

        var fuera = await AddPedidoConDetalleAsync(
            db, usuarioId, PedidoEstado.Cobrado, PedidoTipo.ParaLlevar,
            new DateTime(2026, 9, 10, 8, 0, 0, DateTimeKind.Utc),
            mesaId: null,
            (agua, 20, 300m));
        db.Pagos.Add(new Pago
        {
            PedidoId = fuera.Id,
            Metodo = PagoMetodo.Efectivo,
            Estado = PagoEstado.Completado,
            Monto = 6000m,
            FechaPago = new DateTime(2026, 9, 9, 23, 0, 0, DateTimeKind.Utc),
            CajaId = cajaId
        });

        var conAnulado = await AddPedidoConDetalleAsync(
            db, usuarioId, PedidoEstado.Cobrado, PedidoTipo.ParaLlevar,
            new DateTime(2026, 9, 10, 9, 0, 0, DateTimeKind.Utc),
            mesaId: null,
            (milanesa, 1, 2000m));
        db.Pagos.AddRange(
            new Pago
            {
                PedidoId = conAnulado.Id,
                Metodo = PagoMetodo.Efectivo,
                Estado = PagoEstado.Anulado,
                Monto = 2000m,
                FechaPago = new DateTime(2026, 9, 11, 10, 0, 0, DateTimeKind.Utc),
                CajaId = cajaId
            },
            new Pago
            {
                PedidoId = conAnulado.Id,
                Metodo = PagoMetodo.Transferencia,
                Estado = PagoEstado.Completado,
                Monto = 2000m,
                FechaPago = new DateTime(2026, 9, 10, 20, 0, 0, DateTimeKind.Utc),
                CajaId = cajaId
            });
        await db.SaveChangesAsync();

        var dto = await sut.GetByFechaAsync(dia);

        Assert.Equal(1000m, dto.TotalEfectivo);
        Assert.Equal(3, dto.Productos.Count);
        Assert.Equal(empanada.Id, dto.Productos[0].ProductoId);
        Assert.Equal("Empanada", dto.Productos[0].Nombre);
        Assert.Equal(5, dto.Productos[0].CantidadVendida);
        Assert.Equal(2500m, dto.Productos[0].ImporteLineas);
        Assert.Equal("Agua", dto.Productos[1].Nombre);
        Assert.Equal(3, dto.Productos[1].CantidadVendida);
        Assert.Equal("Milanesa", dto.Productos[2].Nombre);
        Assert.Equal(3, dto.Productos[2].CantidadVendida);
        Assert.Equal(6000m, dto.Productos[2].ImporteLineas);

        Assert.Equal(3, dto.Ventas.Count);
        Assert.Equal(cobrado.Id, dto.Ventas[0].PedidoId);
        Assert.Equal(PedidoTipo.Local, dto.Ventas[0].Tipo);
        Assert.Equal(3, dto.Ventas[0].MesaNumero);
        Assert.Equal(6500m, dto.Ventas[0].Total);
        Assert.Equal(new DateTime(2026, 9, 10, 18, 0, 0, DateTimeKind.Utc), dto.Ventas[0].FechaCobro);
        Assert.Equal(2, dto.Ventas[0].Lineas.Count);
        Assert.Equal(2, dto.Ventas[0].Lineas[0].Cantidad);
        Assert.Equal("Milanesa", dto.Ventas[0].Lineas[0].Producto);
        Assert.Equal(2000m, dto.Ventas[0].Lineas[0].PrecioUnitario);
        Assert.Equal(4000m, dto.Ventas[0].Lineas[0].Importe);
        Assert.Single(dto.Ventas[0].Pagos);
        Assert.Equal(PagoMetodo.Efectivo, dto.Ventas[0].Pagos[0].Metodo);
        Assert.Equal(6500m, dto.Ventas[0].Pagos[0].Monto);

        Assert.Equal(cobradoAgua.Id, dto.Ventas[1].PedidoId);
        Assert.Null(dto.Ventas[1].MesaNumero);

        Assert.Equal(conAnulado.Id, dto.Ventas[2].PedidoId);
        Assert.Single(dto.Ventas[2].Pagos);
        Assert.Equal(PagoMetodo.Transferencia, dto.Ventas[2].Pagos[0].Metodo);
        Assert.DoesNotContain(dto.Ventas, v => v.PedidoId == parcial.Id);
        Assert.DoesNotContain(dto.Ventas, v => v.PedidoId == fuera.Id);
    }

    [Fact]
    public async Task GetByFecha_SiDejaDeEstarCobrado_SaleDelListado()
    {
        var (sut, db) = CreateSut();
        var dia = new DateOnly(2026, 9, 10);
        var (cajaId, usuarioId) = await SeedCajaYUsuarioAsync(db, dia);
        var producto = await AddProductoAsync(db, "Provoleta", 1200m);
        var pedido = await AddPedidoConDetalleAsync(
            db, usuarioId, PedidoEstado.Cobrado, PedidoTipo.ParaLlevar,
            new DateTime(2026, 9, 10, 10, 0, 0, DateTimeKind.Utc),
            mesaId: null,
            (producto, 4, 1200m));
        db.Pagos.Add(new Pago
        {
            PedidoId = pedido.Id,
            Metodo = PagoMetodo.Efectivo,
            Estado = PagoEstado.Completado,
            Monto = 4800m,
            FechaPago = new DateTime(2026, 9, 10, 16, 0, 0, DateTimeKind.Utc),
            CajaId = cajaId
        });
        await db.SaveChangesAsync();

        var antes = await sut.GetByFechaAsync(dia);
        Assert.Single(antes.Productos);
        Assert.Single(antes.Ventas);

        pedido.Estado = PedidoEstado.Listo;
        await db.SaveChangesAsync();

        var despues = await sut.GetByFechaAsync(dia);
        Assert.Empty(despues.Productos);
        Assert.Empty(despues.Ventas);
    }

    [Fact]
    public async Task ExportCsv_ContieneColumnasYValores()
    {
        var (sut, db) = CreateSut();
        var fecha = new DateOnly(2026, 9, 12);
        db.Cajas.Add(new Caja
        {
            Fecha = fecha,
            TotalEfectivo = 11.00m,
            TotalTarjeta = 22.00m,
            TotalTransferencia = 33.00m
        });
        await db.SaveChangesAsync();

        var file = await sut.ExportCsvAsync(fecha);
        var text = Encoding.UTF8.GetString(file.Content);

        Assert.Equal("text/csv", file.ContentType);
        Assert.Equal("caja-2026-09-12.csv", file.FileName);
        Assert.Contains("Fecha", text);
        Assert.Contains("TotalEfectivo", text);
        Assert.Contains("TotalTarjeta", text);
        Assert.Contains("TotalTransferencia", text);
        Assert.Contains("Total", text);
        Assert.Contains("2026-09-12", text);
        Assert.Contains("11.00", text);
        Assert.Contains("22.00", text);
        Assert.Contains("33.00", text);
        Assert.Contains("66.00", text);
        Assert.DoesNotContain("Producto", text);
        Assert.DoesNotContain("CantidadVendida", text);
    }

    [Fact]
    public async Task ExportPdf_ContentTypeYBytesValidos()
    {
        var (sut, _) = CreateSut();
        var fecha = new DateOnly(2026, 9, 12);

        var file = await sut.ExportPdfAsync(fecha);

        Assert.Equal("application/pdf", file.ContentType);
        Assert.Equal("caja-2026-09-12.pdf", file.FileName);
        Assert.True(file.Content.Length > 100);
        Assert.Equal(0x25, file.Content[0]);
        Assert.Equal(0x50, file.Content[1]);
        Assert.Equal(0x44, file.Content[2]);
        Assert.Equal(0x46, file.Content[3]);
    }

    private static async Task<(int CajaId, int UsuarioId)> SeedCajaYUsuarioAsync(AppDbContext db, DateOnly dia)
    {
        var rol = new Rol { Nombre = RolesSistema.Admin, Descripcion = "Admin" };
        db.Roles.Add(rol);
        await db.SaveChangesAsync();
        var usuario = new Usuario
        {
            Nombre = "Admin Test",
            Email = $"admin-{Guid.NewGuid():N}@test.local",
            PasswordHash = "hash",
            RolId = rol.Id,
            Estado = "Activo"
        };
        db.Usuarios.Add(usuario);
        db.Cajas.Add(new Caja { Fecha = dia });
        await db.SaveChangesAsync();
        return (db.Cajas.Single(c => c.Fecha == dia).Id, usuario.Id);
    }

    private static async Task<Producto> AddProductoAsync(
        AppDbContext db, string nombre, decimal precio, bool activo = true)
    {
        var producto = new Producto
        {
            Nombre = nombre,
            Precio = precio,
            Categoria = "Platos",
            Activo = activo
        };
        db.Productos.Add(producto);
        await db.SaveChangesAsync();
        return producto;
    }

    private static async Task<Mesa> AddMesaAsync(AppDbContext db, int numero)
    {
        var mesa = new Mesa { Numero = numero, Capacidad = 4, AmbienteId = 1 };
        db.Mesas.Add(mesa);
        await db.SaveChangesAsync();
        return mesa;
    }

    private static async Task<Pedido> AddPedidoConDetalleAsync(
        AppDbContext db,
        int usuarioId,
        string estado,
        string tipo,
        DateTime fechaCreacion,
        int? mesaId,
        params (Producto Producto, int Cantidad, decimal PrecioUnitario)[] lineas)
    {
        var subtotal = lineas.Sum(l => l.Cantidad * l.PrecioUnitario);
        var pedido = new Pedido
        {
            Tipo = tipo,
            Estado = estado,
            Subtotal = subtotal,
            Total = subtotal,
            CreadoPorUsuarioId = usuarioId,
            FechaCreacion = fechaCreacion,
            MesaId = mesaId
        };
        db.Pedidos.Add(pedido);
        await db.SaveChangesAsync();
        foreach (var l in lineas)
        {
            db.DetallePedidos.Add(new DetallePedido
            {
                PedidoId = pedido.Id,
                ProductoId = l.Producto.Id,
                Cantidad = l.Cantidad,
                PrecioUnitario = l.PrecioUnitario
            });
        }
        await db.SaveChangesAsync();
        return pedido;
    }
}
