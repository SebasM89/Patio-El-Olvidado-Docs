using Microsoft.EntityFrameworkCore;
using PatioElOlvidado.Application.Common;
using PatioElOlvidado.Application.DTOs.Productos;
using PatioElOlvidado.Application.Services;
using PatioElOlvidado.Domain.Entities;
using PatioElOlvidado.Infrastructure.Persistence;
using PatioElOlvidado.Infrastructure.Repositories;

namespace PatioElOlvidado.Application.Tests;

public class ProductoServiceTests
{
    private static (ProductoService Service, AppDbContext Db) CreateSut()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        var db = new AppDbContext(options);
        var service = new ProductoService(
            new ProductoRepository(db),
            new PromocionRepository(db),
            new UnitOfWork(db));
        return (service, db);
    }

    [Fact]
    public async Task Create_PersistsProducto()
    {
        var (service, db) = CreateSut();

        var created = await service.CreateAsync(new CreateProductoRequest
        {
            Nombre = "Pizza",
            Descripcion = "Muzzarella",
            Precio = 5000m,
            Categoria = "Platos",
            Etiquetas = "clasico, queso",
            Activo = true
        });

        Assert.True(created.Id > 0);
        Assert.Equal("Pizza", created.Nombre);
        Assert.Equal("clasico,queso", created.Etiquetas);
        Assert.Equal(1, await db.Productos.CountAsync());
    }

    [Fact]
    public async Task Update_ChangesFields()
    {
        var (service, _) = CreateSut();
        var created = await service.CreateAsync(new CreateProductoRequest
        {
            Nombre = "Sopa",
            Precio = 2000m,
            Categoria = "Entradas"
        });

        var updated = await service.UpdateAsync(created.Id, new UpdateProductoRequest
        {
            Nombre = "Sopa del día",
            Descripcion = "Calabaza",
            Precio = 2200m,
            Categoria = "Entradas",
            Activo = true
        });

        Assert.Equal("Sopa del día", updated.Nombre);
        Assert.Equal(2200m, updated.Precio);
        Assert.Equal("Calabaza", updated.Descripcion);
    }

    [Fact]
    public async Task List_FiltersByQ_Categoria_Etiqueta()
    {
        var (service, _) = CreateSut();
        await service.CreateAsync(new CreateProductoRequest
        {
            Nombre = "Empanada",
            Precio = 1000m,
            Categoria = "Entradas",
            Etiquetas = "horno,clasico"
        });
        await service.CreateAsync(new CreateProductoRequest
        {
            Nombre = "Limonada",
            Precio = 1500m,
            Categoria = "Bebidas",
            Etiquetas = "fresco"
        });
        await service.CreateAsync(new CreateProductoRequest
        {
            Nombre = "Milanesa",
            Precio = 8000m,
            Categoria = "Platos",
            Etiquetas = "clasico"
        });

        var byQ = await service.ListAsync(new ProductoFilterQuery { Q = "Limo" });
        Assert.Single(byQ);
        Assert.Equal("Limonada", byQ[0].Nombre);

        var byCat = await service.ListAsync(new ProductoFilterQuery { Categoria = "Entradas" });
        Assert.Single(byCat);

        var byTag = await service.ListAsync(new ProductoFilterQuery { Etiqueta = "clasico" });
        Assert.Equal(2, byTag.Count);
    }

    [Fact]
    public async Task Delete_SoftDeletes_AndHiddenFromDefaultList()
    {
        var (service, db) = CreateSut();
        var created = await service.CreateAsync(new CreateProductoRequest
        {
            Nombre = "Temporal",
            Precio = 100m,
            Categoria = "Otros"
        });

        await service.DeleteAsync(created.Id);

        var entity = await db.Productos.SingleAsync();
        Assert.False(entity.Activo);

        var listDefault = await service.ListAsync(new ProductoFilterQuery());
        Assert.Empty(listDefault);

        var listAll = await service.ListAsync(new ProductoFilterQuery { SoloActivos = false });
        Assert.Single(listAll);
        Assert.False(listAll[0].Activo);
    }

    [Fact]
    public async Task Update_NotFound_ThrowsAppException()
    {
        var (service, _) = CreateSut();

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            service.UpdateAsync(999, new UpdateProductoRequest
            {
                Nombre = "X",
                Precio = 1,
                Categoria = "Y"
            }));

        Assert.Equal(404, ex.StatusCode);
    }

    [Fact]
    public async Task Delete_DesactivaPromocionesActivasQueIncluyenElProducto()
    {
        var (service, db) = CreateSut();
        var agua = await service.CreateAsync(new CreateProductoRequest
        {
            Nombre = "Agua mineral 1,5 L",
            Precio = 1500m,
            Categoria = "Bebidas"
        });
        var otra = await service.CreateAsync(new CreateProductoRequest
        {
            Nombre = "Limonada",
            Precio = 1800m,
            Categoria = "Bebidas"
        });

        var promoAgua = NuevaPromocion("Promo agua", agua.Id);
        var promoOtra = NuevaPromocion("Promo limonada", otra.Id);
        var promoYaInactiva = NuevaPromocion("Promo pausada", agua.Id, activo: false);
        db.Promociones.AddRange(promoAgua, promoOtra, promoYaInactiva);
        await db.SaveChangesAsync();

        var baja = await service.DeleteAsync(agua.Id);

        Assert.False(baja.Activo);
        Assert.Equal(1, baja.PromocionesDesactivadas);
        Assert.False((await db.Promociones.SingleAsync(p => p.Id == promoAgua.Id)).Activo);
        Assert.True((await db.Promociones.SingleAsync(p => p.Id == promoOtra.Id)).Activo);
        Assert.False((await db.Promociones.SingleAsync(p => p.Id == promoYaInactiva.Id)).Activo);
    }

    [Fact]
    public async Task Update_AlDesactivar_DesactivaPromocionesYLasReactivaAlVolverActivo()
    {
        var (service, db) = CreateSut();
        var agua = await service.CreateAsync(new CreateProductoRequest
        {
            Nombre = "Agua mineral 1,5 L",
            Precio = 1500m,
            Categoria = "Bebidas"
        });
        var promo = NuevaPromocion("Promo agua", agua.Id);
        db.Promociones.Add(promo);
        await db.SaveChangesAsync();

        var baja = await service.UpdateAsync(agua.Id, new UpdateProductoRequest
        {
            Nombre = agua.Nombre,
            Precio = agua.Precio,
            Categoria = agua.Categoria,
            Activo = false
        });

        Assert.False(baja.Activo);
        Assert.Equal(1, baja.PromocionesDesactivadas);
        Assert.False((await db.Promociones.SingleAsync(p => p.Id == promo.Id)).Activo);

        var reactivada = await service.UpdateAsync(agua.Id, new UpdateProductoRequest
        {
            Nombre = agua.Nombre,
            Precio = agua.Precio,
            Categoria = agua.Categoria,
            Activo = true
        });

        Assert.True(reactivada.Activo);
        Assert.Equal(0, reactivada.PromocionesDesactivadas);
        Assert.Equal(1, reactivada.PromocionesReactivadas);
        Assert.True((await db.Promociones.SingleAsync(p => p.Id == promo.Id)).Activo);
    }

    [Fact]
    public async Task Update_AlReactivar_NoReactivaPromocionFueraDeVigencia()
    {
        var (service, db) = CreateSut();
        var agua = await service.CreateAsync(new CreateProductoRequest
        {
            Nombre = "Agua",
            Precio = 1500m,
            Categoria = "Bebidas"
        });
        var promo = NuevaPromocion("Promo vencida", agua.Id);
        promo.VigenteDesde = new DateOnly(2020, 1, 1);
        promo.VigenteHasta = new DateOnly(2020, 12, 31);
        db.Promociones.Add(promo);
        await db.SaveChangesAsync();

        await service.UpdateAsync(agua.Id, new UpdateProductoRequest
        {
            Nombre = agua.Nombre,
            Precio = agua.Precio,
            Categoria = agua.Categoria,
            Activo = false
        });

        var reactivada = await service.UpdateAsync(agua.Id, new UpdateProductoRequest
        {
            Nombre = agua.Nombre,
            Precio = agua.Precio,
            Categoria = agua.Categoria,
            Activo = true
        });

        Assert.Equal(0, reactivada.PromocionesReactivadas);
        Assert.False((await db.Promociones.SingleAsync(p => p.Id == promo.Id)).Activo);
    }

    [Fact]
    public async Task Update_AlReactivar_ReactivaPromoConOtraComidaAunInactivaSiHayAlMenosUnaActiva()
    {
        var (service, db) = CreateSut();
        var agua = await service.CreateAsync(new CreateProductoRequest
        {
            Nombre = "Agua",
            Precio = 1500m,
            Categoria = "Bebidas"
        });
        var limonada = await service.CreateAsync(new CreateProductoRequest
        {
            Nombre = "Limonada",
            Precio = 1800m,
            Categoria = "Bebidas"
        });

        var promo = NuevaPromocion("Combo parcial", agua.Id);
        promo.Productos.Add(new PromocionProducto { ProductoId = limonada.Id });
        db.Promociones.Add(promo);
        await db.SaveChangesAsync();

        await service.UpdateAsync(agua.Id, new UpdateProductoRequest
        {
            Nombre = agua.Nombre,
            Precio = agua.Precio,
            Categoria = agua.Categoria,
            Activo = false
        });
        await service.UpdateAsync(limonada.Id, new UpdateProductoRequest
        {
            Nombre = limonada.Nombre,
            Precio = limonada.Precio,
            Categoria = limonada.Categoria,
            Activo = false
        });

        var reactivada = await service.UpdateAsync(agua.Id, new UpdateProductoRequest
        {
            Nombre = agua.Nombre,
            Precio = agua.Precio,
            Categoria = agua.Categoria,
            Activo = true
        });

        Assert.Equal(1, reactivada.PromocionesReactivadas);
        Assert.True((await db.Promociones.SingleAsync(p => p.Id == promo.Id)).Activo);
    }

    [Fact]
    public async Task Delete_DesactivaPromocionActivaSinComida()
    {
        var (service, db) = CreateSut();
        var agua = await service.CreateAsync(new CreateProductoRequest
        {
            Nombre = "Agua mineral 1,5 L",
            Precio = 1500m,
            Categoria = "Bebidas"
        });
        db.Promociones.Add(new Promocion
        {
            Nombre = "Sin comida",
            Descripcion = "Quedó sin producto",
            Tipo = "Comida",
            Alcance = "General",
            ComprasCada = 1,
            VigenteDesde = new DateOnly(2026, 1, 1),
            VigenteHasta = new DateOnly(2028, 12, 31),
            Activo = true
        });
        await db.SaveChangesAsync();

        await service.DeleteAsync(agua.Id);

        Assert.False((await db.Promociones.SingleAsync(p => p.Nombre == "Sin comida")).Activo);
    }

    private static Promocion NuevaPromocion(string nombre, int productoId, bool activo = true) => new()
    {
        Nombre = nombre,
        Descripcion = "Incluye el producto",
        Tipo = "Bebida",
        Alcance = "General",
        ComprasCada = 1,
        VigenteDesde = new DateOnly(2026, 1, 1),
        VigenteHasta = new DateOnly(2028, 12, 31),
        Activo = activo,
        Productos = [new PromocionProducto { ProductoId = productoId }]
    };
}
