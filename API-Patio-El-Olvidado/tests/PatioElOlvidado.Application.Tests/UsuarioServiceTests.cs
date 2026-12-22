using System.Reflection;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using PatioElOlvidado.Application.Common;
using PatioElOlvidado.Application.DTOs.Usuarios;
using PatioElOlvidado.Application.Services;
using PatioElOlvidado.Domain.Entities;
using PatioElOlvidado.Domain.Enums;
using PatioElOlvidado.Infrastructure.Persistence;
using PatioElOlvidado.Infrastructure.Repositories;
using PatioElOlvidado.Infrastructure.Security;

namespace PatioElOlvidado.Application.Tests;

public class UsuarioServiceTests
{
    private static (
        UsuarioService Service,
        AppDbContext Db,
        BcryptPasswordHasher Hasher,
        Rol Admin,
        Rol Empleado,
        Rol Cliente,
        Puesto Puesto) CreateSut()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        var db = new AppDbContext(options);

        var admin = new Rol { Nombre = RolesSistema.Admin, Descripcion = "Admin" };
        var empleado = new Rol { Nombre = RolesSistema.Empleado, Descripcion = "Empleado" };
        var cliente = new Rol { Nombre = RolesSistema.Cliente, Descripcion = "Cliente" };
        db.Roles.AddRange(admin, empleado, cliente);
        var puesto = new Puesto { Nombre = "Mozo" };
        db.Puestos.Add(puesto);
        db.SaveChanges();

        var hasher = new BcryptPasswordHasher();
        var service = new UsuarioService(
            new UsuarioRepository(db),
            new RolRepository(db),
            new ClienteRepository(db),
            new EmpleadoRepository(db),
            new PuestoRepository(db),
            new ProveedorRepository(db),
            new RefreshTokenRepository(db),
            hasher,
            new UnitOfWork(db));

        return (service, db, hasher, admin, empleado, cliente, puesto);
    }

    private static CreateUsuarioRequest AltaEmpleado(
        string nombre,
        string email,
        int rolId,
        int puestoId,
        decimal tarifa = 2500m,
        int? empleadoId = null,
        string? telefono = null) => new()
    {
        Nombre = nombre,
        Email = email,
        Password = "ClaveSegura1",
        RolId = rolId,
        PuestoId = puestoId,
        TarifaHora = tarifa,
        EmpleadoId = empleadoId,
        Telefono = telefono
    };

    [Fact]
    public async Task Create_NormalizaEmail_HasheaPassword_DtoSinHash()
    {
        var (service, db, hasher, admin, _, _, _) = CreateSut();
        const string plain = "ClaveSegura1";

        var dto = await service.CreateAsync(new CreateUsuarioRequest
        {
            Nombre = " Ana ",
            Email = " Ana@TEST.local ",
            Password = plain,
            RolId = admin.Id
        });

        Assert.Equal("Ana", dto.Nombre);
        Assert.Equal("ana@test.local", dto.Email);
        Assert.Equal(UsuarioEstado.Activo, dto.Estado);
        Assert.Equal(RolesSistema.Admin, dto.RolNombre);
        Assert.Null(dto.ClienteId);
        Assert.Null(dto.Visitas);
        Assert.Null(typeof(UsuarioDto).GetProperty("PasswordHash"));
        Assert.Null(typeof(UsuarioDto).GetProperty("Password"));

        var json = JsonSerializer.Serialize(dto);
        Assert.DoesNotContain("passwordHash", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(plain, json, StringComparison.Ordinal);

        var stored = await db.Usuarios.FirstAsync(u => u.Id == dto.Id);
        Assert.NotNull(stored.PasswordHash);
        Assert.NotEqual(plain, stored.PasswordHash);
        Assert.StartsWith("$2", stored.PasswordHash, StringComparison.Ordinal);
        Assert.True(hasher.Verify(plain, stored.PasswordHash));
        Assert.DoesNotContain(stored.PasswordHash, json, StringComparison.Ordinal);
        Assert.Equal(0, stored.IntentosFallidos);
    }

    [Fact]
    public async Task Create_EmailDuplicado_IgnoraMayusculas_409()
    {
        var (service, _, _, admin, _, _, _) = CreateSut();
        await service.CreateAsync(new CreateUsuarioRequest
        {
            Nombre = "Uno",
            Email = "dup@test.local",
            Password = "ClaveSegura1",
            RolId = admin.Id
        });

        var ex = await Assert.ThrowsAsync<AppException>(() => service.CreateAsync(new CreateUsuarioRequest
        {
            Nombre = "Dos",
            Email = "DUP@test.local",
            Password = "ClaveSegura1",
            RolId = admin.Id
        }));

        Assert.Equal(409, ex.StatusCode);
    }

    [Fact]
    public async Task Create_EmailDeUsuarioInactivo_409()
    {
        var (service, _, _, admin, _, _, _) = CreateSut();
        await service.CreateAsync(new CreateUsuarioRequest
        {
            Nombre = "Admin Extra",
            Email = "admin.extra.baja@test.local",
            Password = "ClaveSegura1",
            RolId = admin.Id
        });
        var inactivo = await service.CreateAsync(new CreateUsuarioRequest
        {
            Nombre = "Baja Uno",
            Email = "baja.uno@test.local",
            Password = "ClaveSegura1",
            RolId = admin.Id
        });
        await service.CambiarEstadoAsync(
            inactivo.Id,
            new CambiarEstadoUsuarioRequest { Estado = UsuarioEstado.Inactivo },
            actorUsuarioId: 999);

        var ex = await Assert.ThrowsAsync<AppException>(() => service.CreateAsync(new CreateUsuarioRequest
        {
            Nombre = "Nuevo Dos",
            Email = " BAJA.UNO@test.local ",
            Password = "ClaveSegura1",
            RolId = admin.Id
        }));

        Assert.Equal(409, ex.StatusCode);
    }

    [Fact]
    public async Task Create_EmailDeProveedor_409()
    {
        var (service, db, _, admin, _, _, _) = CreateSut();
        db.Proveedores.Add(new Proveedor
        {
            Nombre = "Almacen Central",
            Email = "almacen@central.local",
            Activo = true
        });
        await db.SaveChangesAsync();

        var ex = await Assert.ThrowsAsync<AppException>(() => service.CreateAsync(new CreateUsuarioRequest
        {
            Nombre = "Admin Dos",
            Email = "Almacen@Central.local",
            Password = "ClaveSegura1",
            RolId = admin.Id
        }));

        Assert.Equal(409, ex.StatusCode);
        Assert.Equal(0, await db.Usuarios.CountAsync());
    }

    [Fact]
    public async Task Update_EmailDeOtraCuenta_409()
    {
        var (service, db, _, admin, _, _, _) = CreateSut();
        var uno = await service.CreateAsync(new CreateUsuarioRequest
        {
            Nombre = "Cuenta Uno",
            Email = "uno@test.local",
            Password = "ClaveSegura1",
            RolId = admin.Id
        });
        await service.CreateAsync(new CreateUsuarioRequest
        {
            Nombre = "Cuenta Dos",
            Email = "dos@test.local",
            Password = "ClaveSegura1",
            RolId = admin.Id
        });

        var ex = await Assert.ThrowsAsync<AppException>(() => service.UpdateAsync(uno.Id, new UpdateUsuarioRequest
        {
            Nombre = "Cuenta Uno",
            Email = "DOS@test.local",
            RolId = admin.Id
        }));

        Assert.Equal(409, ex.StatusCode);
        Assert.Equal("uno@test.local", (await db.Usuarios.FirstAsync(u => u.Id == uno.Id)).Email);
    }

    [Fact]
    public async Task Update_MismoEmail_Ok()
    {
        var (service, _, _, admin, _, _, _) = CreateSut();
        var created = await service.CreateAsync(new CreateUsuarioRequest
        {
            Nombre = "Cuenta Uno",
            Email = "mismo.email@test.local",
            Password = "ClaveSegura1",
            RolId = admin.Id
        });

        var updated = await service.UpdateAsync(created.Id, new UpdateUsuarioRequest
        {
            Nombre = "Cuenta Edit",
            Email = " Mismo.Email@test.local ",
            RolId = admin.Id
        });

        Assert.Equal("Cuenta Edit", updated.Nombre);
        Assert.Equal("mismo.email@test.local", updated.Email);
    }

    [Fact]
    public async Task Update_EmailDeProveedor_409()
    {
        var (service, db, _, admin, _, _, _) = CreateSut();
        db.Proveedores.Add(new Proveedor
        {
            Nombre = "Almacen Central",
            Email = "almacen@central.local",
            Activo = false
        });
        await db.SaveChangesAsync();
        var created = await service.CreateAsync(new CreateUsuarioRequest
        {
            Nombre = "Admin Devv",
            Email = "admin.devv@test.local",
            Password = "ClaveSegura1",
            RolId = admin.Id
        });

        var ex = await Assert.ThrowsAsync<AppException>(() => service.UpdateAsync(created.Id, new UpdateUsuarioRequest
        {
            Nombre = "Admin Devv",
            Email = "almacen@central.local",
            RolId = admin.Id
        }));

        Assert.Equal(409, ex.StatusCode);
        Assert.Equal("admin.devv@test.local", (await db.Usuarios.FirstAsync(u => u.Id == created.Id)).Email);
    }

    [Fact]
    public async Task Update_PasswordOpcional_NoPisaHashSiVieneVacia()
    {
        var (service, db, hasher, admin, _, _, _) = CreateSut();
        var created = await service.CreateAsync(new CreateUsuarioRequest
        {
            Nombre = "Ana",
            Email = "ana@test.local",
            Password = "ClaveSegura1",
            RolId = admin.Id
        });
        var hashOriginal = (await db.Usuarios.FirstAsync(u => u.Id == created.Id)).PasswordHash;

        var updated = await service.UpdateAsync(created.Id, new UpdateUsuarioRequest
        {
            Nombre = "Ana Edit",
            Email = "ana@test.local",
            RolId = admin.Id,
            Password = "   "
        });

        var stored = await db.Usuarios.FirstAsync(u => u.Id == created.Id);
        Assert.NotNull(stored.PasswordHash);
        Assert.Equal(hashOriginal, stored.PasswordHash);
        Assert.Equal("Ana Edit", updated.Nombre);
        Assert.True(hasher.Verify("ClaveSegura1", stored.PasswordHash));

        await service.UpdateAsync(created.Id, new UpdateUsuarioRequest
        {
            Nombre = "Ana Edit",
            Email = "ana@test.local",
            RolId = admin.Id,
            Password = "OtraClave99"
        });

        stored = await db.Usuarios.FirstAsync(u => u.Id == created.Id);
        Assert.NotNull(stored.PasswordHash);
        Assert.NotEqual(hashOriginal, stored.PasswordHash);
        Assert.True(hasher.Verify("OtraClave99", stored.PasswordHash));
        Assert.False(hasher.Verify("ClaveSegura1", stored.PasswordHash));
    }

    [Fact]
    public async Task Update_GoogleCliente_A_Empleado_DesvinculaClienteInactivo_RevocaRefresh_CreaFicha()
    {
        var (service, db, _, _, empleadoRol, clienteRol, puesto) = CreateSut();
        var created = await service.CreateAsync(new CreateUsuarioRequest
        {
            Nombre = "Google Clien",
            Email = "google.clien@test.local",
            Password = "ClaveSegura1",
            RolId = clienteRol.Id
        });
        var usuario = await db.Usuarios.FirstAsync(u => u.Id == created.Id);
        usuario.AuthProvider = AuthProvider.Google;
        usuario.GoogleSub = "sub-promo-emp";
        usuario.PasswordHash = null;

        var ficha = new Cliente
        {
            Nombre = "Ficha Google",
            Telefono = "N/A",
            Email = "google.clien@test.local",
            UsuarioId = created.Id,
            Activo = true
        };
        db.Clientes.Add(ficha);
        db.RefreshTokens.Add(new RefreshToken
        {
            UsuarioId = created.Id,
            Token = "vivo-promo",
            ExpiresAt = DateTime.UtcNow.AddHours(2),
            CreatedAt = DateTime.UtcNow
        });
        await db.SaveChangesAsync();
        var clienteId = ficha.Id;

        var updated = await service.UpdateAsync(created.Id, new UpdateUsuarioRequest
        {
            Nombre = "Google Clien",
            Email = "google.clien@test.local",
            RolId = empleadoRol.Id,
            PuestoId = puesto.Id,
            TarifaHora = 2500m
        });

        Assert.Equal(RolesSistema.Empleado, updated.RolNombre);
        Assert.Equal(empleadoRol.Id, updated.RolId);
        Assert.Null(updated.ClienteId);
        Assert.Null(updated.Visitas);

        var cliente = await db.Clientes.FirstAsync(c => c.Id == clienteId);
        Assert.Null(cliente.UsuarioId);
        Assert.False(cliente.Activo);

        var fichaEmp = Assert.Single(db.Empleados.Where(e => e.UsuarioId == created.Id));
        Assert.Equal("Google Clien", fichaEmp.Nombre);
        Assert.Equal(puesto.Id, fichaEmp.PuestoId);
        Assert.Equal(2500m, fichaEmp.TarifaHora);

        var token = await db.RefreshTokens.FirstAsync(t => t.Token == "vivo-promo");
        Assert.NotNull(token.RevokedAt);
    }

    [Fact]
    public async Task Update_GoogleCliente_A_Admin_DesvinculaClienteInactivo()
    {
        var (service, db, _, admin, _, clienteRol, _) = CreateSut();
        var created = await service.CreateAsync(new CreateUsuarioRequest
        {
            Nombre = "Google Admin",
            Email = "google.admin@test.local",
            Password = "ClaveSegura1",
            RolId = clienteRol.Id
        });
        db.Clientes.Add(new Cliente
        {
            Nombre = "Ficha",
            Telefono = "N/A",
            UsuarioId = created.Id,
            Activo = true
        });
        await db.SaveChangesAsync();

        var updated = await service.UpdateAsync(created.Id, new UpdateUsuarioRequest
        {
            Nombre = "Google Admin",
            Email = "google.admin@test.local",
            RolId = admin.Id
        });

        Assert.Equal(RolesSistema.Admin, updated.RolNombre);
        Assert.Null(updated.ClienteId);
        Assert.Null(updated.Visitas);
        var cliente = await db.Clientes.SingleAsync();
        Assert.Null(cliente.UsuarioId);
        Assert.False(cliente.Activo);
    }

    [Fact]
    public async Task Update_Empleado_A_OtroRol_ConservaVinculoFicha_SinSoftDelete()
    {
        var (service, db, _, admin, empleadoRol, _, puesto) = CreateSut();
        await service.CreateAsync(new CreateUsuarioRequest
        {
            Nombre = "Otro Admin",
            Email = "otro.admin@test.local",
            Password = "ClaveSegura1",
            RolId = admin.Id
        });
        var created = await service.CreateAsync(AltaEmpleado("Emp Uno", "emp@test.local", empleadoRol.Id, puesto.Id, 1000m));

        var updated = await service.UpdateAsync(created.Id, new UpdateUsuarioRequest
        {
            Nombre = "Emp Uno",
            Email = "emp@test.local",
            RolId = admin.Id
        });

        Assert.Equal(RolesSistema.Admin, updated.RolNombre);
        var empleado = await db.Empleados.SingleAsync();
        Assert.Equal(created.Id, empleado.UsuarioId);
        Assert.True(empleado.Activo);
        Assert.Equal(1000m, empleado.TarifaHora);
    }

    [Fact]
    public async Task Update_RePromocionAEmpleado_ReutilizaFicha_SinPedirPuestoTarifa()
    {
        var (service, db, _, admin, empleadoRol, _, puesto) = CreateSut();
        await service.CreateAsync(new CreateUsuarioRequest
        {
            Nombre = "Otro Admin",
            Email = "otro.admin.re@test.local",
            Password = "ClaveSegura1",
            RolId = admin.Id
        });
        var created = await service.CreateAsync(AltaEmpleado(
            "Emp Re",
            "emp.re@test.local",
            empleadoRol.Id,
            puesto.Id,
            1800m,
            telefono: "555"));

        await service.UpdateAsync(created.Id, new UpdateUsuarioRequest
        {
            Nombre = "Emp Re",
            Email = "emp.re@test.local",
            RolId = admin.Id
        });

        var fichaTrasCambio = await db.Empleados.SingleAsync();
        Assert.Equal(created.Id, fichaTrasCambio.UsuarioId);

        var updated = await service.UpdateAsync(created.Id, new UpdateUsuarioRequest
        {
            Nombre = "Emp Re",
            Email = "emp.re@test.local",
            RolId = empleadoRol.Id
        });

        Assert.Equal(RolesSistema.Empleado, updated.RolNombre);
        var ficha = await db.Empleados.SingleAsync();
        Assert.Equal(fichaTrasCambio.Id, ficha.Id);
        Assert.Equal(created.Id, ficha.UsuarioId);
        Assert.Equal(puesto.Id, ficha.PuestoId);
        Assert.Equal(1800m, ficha.TarifaHora);
        Assert.Equal("555", ficha.Telefono);
        Assert.Equal("Emp Re", ficha.Nombre);
    }

    [Fact]
    public async Task Update_RePromocionAEmpleado_EmpleadoIdDistinto_409()
    {
        var (service, db, _, admin, empleadoRol, _, puesto) = CreateSut();
        await service.CreateAsync(new CreateUsuarioRequest
        {
            Nombre = "Otro Admin",
            Email = "otro.admin.409@test.local",
            Password = "ClaveSegura1",
            RolId = admin.Id
        });
        var created = await service.CreateAsync(AltaEmpleado("Emp Link", "emp.link@test.local", empleadoRol.Id, puesto.Id));

        await service.UpdateAsync(created.Id, new UpdateUsuarioRequest
        {
            Nombre = "Emp Link",
            Email = "emp.link@test.local",
            RolId = admin.Id
        });

        var otra = new Empleado
        {
            Nombre = "Ficha Suelta",
            TarifaHora = 1000m,
            UsuarioId = null,
            Activo = true
        };
        db.Empleados.Add(otra);
        await db.SaveChangesAsync();

        var ex = await Assert.ThrowsAsync<AppException>(() => service.UpdateAsync(created.Id, new UpdateUsuarioRequest
        {
            Nombre = "Emp Link",
            Email = "emp.link@test.local",
            RolId = empleadoRol.Id,
            EmpleadoId = otra.Id
        }));

        Assert.Equal(409, ex.StatusCode);
        var stored = await db.Usuarios.FirstAsync(u => u.Id == created.Id);
        Assert.Equal(admin.Id, stored.RolId);
        Assert.Equal(created.Id, (await db.Empleados.FirstAsync(e => e.Nombre == "Emp Link")).UsuarioId);
        Assert.Null((await db.Empleados.FirstAsync(e => e.Id == otra.Id)).UsuarioId);
    }

    [Fact]
    public async Task Update_DemocionACliente_SoloCambiaRol_NoCreaCliente()
    {
        var (service, db, _, admin, _, clienteRol, _) = CreateSut();
        await service.CreateAsync(new CreateUsuarioRequest
        {
            Nombre = "Otro Admin",
            Email = "otro.admin2@test.local",
            Password = "ClaveSegura1",
            RolId = admin.Id
        });
        var created = await service.CreateAsync(new CreateUsuarioRequest
        {
            Nombre = "Admin Demo",
            Email = "demo@test.local",
            Password = "ClaveSegura1",
            RolId = admin.Id
        });

        var updated = await service.UpdateAsync(created.Id, new UpdateUsuarioRequest
        {
            Nombre = "Admin Demo",
            Email = "demo@test.local",
            RolId = clienteRol.Id
        });

        Assert.Equal(RolesSistema.Cliente, updated.RolNombre);
        Assert.Equal(0, await db.Clientes.CountAsync());
    }

    [Fact]
    public async Task Update_VinculadoACliente_MismoRol_Ok()
    {
        var (service, db, _, _, _, clienteRol, _) = CreateSut();
        var created = await service.CreateAsync(new CreateUsuarioRequest
        {
            Nombre = "Clien",
            Email = "mismo@test.local",
            Password = "ClaveSegura1",
            RolId = clienteRol.Id
        });
        db.Clientes.Add(new Cliente
        {
            Nombre = "Ficha",
            Telefono = "222",
            UsuarioId = created.Id,
            Activo = true
        });
        await db.SaveChangesAsync();

        var updated = await service.UpdateAsync(created.Id, new UpdateUsuarioRequest
        {
            Nombre = "Clien Edit",
            Email = "mismo@test.local",
            RolId = clienteRol.Id
        });

        Assert.Equal("Clien Edit", updated.Nombre);
        Assert.Equal(clienteRol.Id, updated.RolId);
        var ficha = await db.Clientes.SingleAsync();
        Assert.Equal(ficha.Id, updated.ClienteId);
        Assert.Equal(0, updated.Visitas);
    }

    [Fact]
    public async Task List_Y_GetById_ConFicha_MapeaClienteIdYVisitas()
    {
        var (service, db, _, _, _, clienteRol, _) = CreateSut();
        var created = await service.CreateAsync(new CreateUsuarioRequest
        {
            Nombre = "Cliente Ficha",
            Email = "cli.ficha@test.local",
            Password = "ClaveSegura1",
            RolId = clienteRol.Id
        });
        Assert.Null(created.ClienteId);
        Assert.Null(created.Visitas);

        db.Clientes.Add(new Cliente
        {
            Nombre = "Ficha Vinculada",
            Telefono = "111",
            UsuarioId = created.Id,
            Visitas = 4,
            Activo = true
        });
        await db.SaveChangesAsync();
        var fichaId = (await db.Clientes.SingleAsync()).Id;

        var listado = await service.ListAsync(new UsuarioFilterQuery { Rol = "cliente" });
        var fila = Assert.Single(listado);
        Assert.Equal(created.Id, fila.Id);
        Assert.Equal(fichaId, fila.ClienteId);
        Assert.Equal(4, fila.Visitas);

        var porId = await service.GetByIdAsync(created.Id);
        Assert.NotNull(porId);
        Assert.Equal(fichaId, porId.ClienteId);
        Assert.Equal(4, porId.Visitas);
    }

    [Fact]
    public async Task List_Y_GetById_SinFicha_ClienteIdYVisitasNull()
    {
        var (service, _, _, admin, _, clienteRol, _) = CreateSut();
        var adminDto = await service.CreateAsync(new CreateUsuarioRequest
        {
            Nombre = "Admin Sin Ficha",
            Email = "admin.sinficha@test.local",
            Password = "ClaveSegura1",
            RolId = admin.Id
        });
        var clienteDto = await service.CreateAsync(new CreateUsuarioRequest
        {
            Nombre = "Cliente Sin Ficha",
            Email = "cli.sinficha@test.local",
            Password = "ClaveSegura1",
            RolId = clienteRol.Id
        });

        Assert.Null(adminDto.ClienteId);
        Assert.Null(adminDto.Visitas);
        Assert.Null(clienteDto.ClienteId);
        Assert.Null(clienteDto.Visitas);

        var listado = await service.ListAsync(new UsuarioFilterQuery());
        Assert.All(listado, u =>
        {
            Assert.Null(u.ClienteId);
            Assert.Null(u.Visitas);
        });

        var adminPorId = await service.GetByIdAsync(adminDto.Id);
        Assert.NotNull(adminPorId);
        Assert.Null(adminPorId.ClienteId);
        Assert.Null(adminPorId.Visitas);
    }

    [Fact]
    public async Task List_FichaInactivaVinculada_SigueMapeando()
    {
        var (service, db, _, _, _, clienteRol, _) = CreateSut();
        var created = await service.CreateAsync(new CreateUsuarioRequest
        {
            Nombre = "Cliente Inactivo",
            Email = "cli.inactivo@test.local",
            Password = "ClaveSegura1",
            RolId = clienteRol.Id
        });
        db.Clientes.Add(new Cliente
        {
            Nombre = "Ficha Inactiva",
            Telefono = "333",
            UsuarioId = created.Id,
            Visitas = 2,
            Activo = false
        });
        await db.SaveChangesAsync();
        var fichaId = (await db.Clientes.SingleAsync()).Id;

        var porId = await service.GetByIdAsync(created.Id);
        Assert.NotNull(porId);
        Assert.Equal(fichaId, porId.ClienteId);
        Assert.Equal(2, porId.Visitas);

        var listado = await service.ListAsync(new UsuarioFilterQuery { Q = "cli.inactivo" });
        var fila = Assert.Single(listado);
        Assert.Equal(fichaId, fila.ClienteId);
        Assert.Equal(2, fila.Visitas);
    }

    [Fact]
    public async Task Update_TrasDesvincular_ClienteIdYVisitasNull()
    {
        var (service, db, _, admin, _, clienteRol, _) = CreateSut();
        await service.CreateAsync(new CreateUsuarioRequest
        {
            Nombre = "Otro Admin",
            Email = "otro.admin.desv@test.local",
            Password = "ClaveSegura1",
            RolId = admin.Id
        });
        var created = await service.CreateAsync(new CreateUsuarioRequest
        {
            Nombre = "Cliente Promo",
            Email = "cli.promo.desv@test.local",
            Password = "ClaveSegura1",
            RolId = clienteRol.Id
        });
        db.Clientes.Add(new Cliente
        {
            Nombre = "Ficha Promo",
            Telefono = "444",
            UsuarioId = created.Id,
            Visitas = 7,
            Activo = true
        });
        await db.SaveChangesAsync();

        var antes = await service.GetByIdAsync(created.Id);
        Assert.NotNull(antes);
        Assert.NotNull(antes.ClienteId);
        Assert.Equal(7, antes.Visitas);

        var updated = await service.UpdateAsync(created.Id, new UpdateUsuarioRequest
        {
            Nombre = "Cliente Promo",
            Email = "cli.promo.desv@test.local",
            RolId = admin.Id
        });

        Assert.Equal(RolesSistema.Admin, updated.RolNombre);
        Assert.Null(updated.ClienteId);
        Assert.Null(updated.Visitas);

        var despues = await service.GetByIdAsync(created.Id);
        Assert.NotNull(despues);
        Assert.Null(despues.ClienteId);
        Assert.Null(despues.Visitas);

        var listado = await service.ListAsync(new UsuarioFilterQuery { Q = "cli.promo.desv" });
        var fila = Assert.Single(listado);
        Assert.Null(fila.ClienteId);
        Assert.Null(fila.Visitas);
    }

    [Fact]
    public async Task CambiarEstado_ConFicha_ConservaClienteIdYVisitas()
    {
        var (service, db, _, admin, _, clienteRol, _) = CreateSut();
        await service.CreateAsync(new CreateUsuarioRequest
        {
            Nombre = "Admin Estado",
            Email = "admin.estado@test.local",
            Password = "ClaveSegura1",
            RolId = admin.Id
        });
        var created = await service.CreateAsync(new CreateUsuarioRequest
        {
            Nombre = "Cliente Estado",
            Email = "cli.estado@test.local",
            Password = "ClaveSegura1",
            RolId = clienteRol.Id
        });
        db.Clientes.Add(new Cliente
        {
            Nombre = "Ficha Estado",
            Telefono = "555",
            UsuarioId = created.Id,
            Visitas = 1,
            Activo = true
        });
        await db.SaveChangesAsync();
        var fichaId = (await db.Clientes.SingleAsync()).Id;

        var dto = await service.CambiarEstadoAsync(
            created.Id,
            new CambiarEstadoUsuarioRequest { Estado = UsuarioEstado.Inactivo },
            actorUsuarioId: 999);

        Assert.Equal(UsuarioEstado.Inactivo, dto.Estado);
        Assert.Equal(fichaId, dto.ClienteId);
        Assert.Equal(1, dto.Visitas);
    }

    [Fact]
    public async Task CambiarEstado_PropioAdmin_400()
    {
        var (service, db, _, admin, _, _, _) = CreateSut();
        var self = await service.CreateAsync(new CreateUsuarioRequest
        {
            Nombre = "Yo",
            Email = "yo@test.local",
            Password = "ClaveSegura1",
            RolId = admin.Id
        });
        await service.CreateAsync(new CreateUsuarioRequest
        {
            Nombre = "Otro",
            Email = "otro@test.local",
            Password = "ClaveSegura1",
            RolId = admin.Id
        });

        var ex = await Assert.ThrowsAsync<AppException>(() => service.CambiarEstadoAsync(
            self.Id,
            new CambiarEstadoUsuarioRequest { Estado = UsuarioEstado.Inactivo },
            self.Id));

        Assert.Equal(400, ex.StatusCode);
        var stored = await db.Usuarios.FirstAsync(u => u.Id == self.Id);
        Assert.Equal(UsuarioEstado.Activo, stored.Estado);
    }

    [Fact]
    public async Task CambiarEstado_UltimoAdminActivo_400_NoRevoca()
    {
        var (service, db, _, admin, _, _, _) = CreateSut();
        var unico = await service.CreateAsync(new CreateUsuarioRequest
        {
            Nombre = "Unico",
            Email = "unico@test.local",
            Password = "ClaveSegura1",
            RolId = admin.Id
        });
        db.RefreshTokens.Add(new RefreshToken
        {
            UsuarioId = unico.Id,
            Token = "activo",
            ExpiresAt = DateTime.UtcNow.AddHours(2),
            CreatedAt = DateTime.UtcNow
        });
        await db.SaveChangesAsync();

        var ex = await Assert.ThrowsAsync<AppException>(() => service.CambiarEstadoAsync(
            unico.Id,
            new CambiarEstadoUsuarioRequest { Estado = "Inactivo" },
            actorUsuarioId: 999));

        Assert.Equal(400, ex.StatusCode);
        var stored = await db.Usuarios.FirstAsync(u => u.Id == unico.Id);
        Assert.Equal(UsuarioEstado.Activo, stored.Estado);
        var token = await db.RefreshTokens.FirstAsync(t => t.UsuarioId == unico.Id);
        Assert.Null(token.RevokedAt);
    }

    [Fact]
    public async Task CambiarEstado_Inactivo_RevocaSoloTokensActivos()
    {
        var (service, db, _, admin, empleadoRol, _, puesto) = CreateSut();
        await service.CreateAsync(new CreateUsuarioRequest
        {
            Nombre = "Admin",
            Email = "admin@test.local",
            Password = "ClaveSegura1",
            RolId = admin.Id
        });
        var target = await service.CreateAsync(AltaEmpleado("Empleado", "emple@test.local", empleadoRol.Id, puesto.Id));

        var yaRevocado = DateTime.UtcNow.AddDays(-1);
        db.RefreshTokens.AddRange(
            new RefreshToken
            {
                UsuarioId = target.Id,
                Token = "vivo",
                ExpiresAt = DateTime.UtcNow.AddHours(4),
                CreatedAt = DateTime.UtcNow
            },
            new RefreshToken
            {
                UsuarioId = target.Id,
                Token = "vencido",
                ExpiresAt = DateTime.UtcNow.AddMinutes(-10),
                CreatedAt = DateTime.UtcNow.AddHours(-2)
            },
            new RefreshToken
            {
                UsuarioId = target.Id,
                Token = "ya-revocado",
                ExpiresAt = DateTime.UtcNow.AddHours(4),
                CreatedAt = DateTime.UtcNow.AddDays(-2),
                RevokedAt = yaRevocado
            });
        await db.SaveChangesAsync();

        var dto = await service.CambiarEstadoAsync(
            target.Id,
            new CambiarEstadoUsuarioRequest { Estado = UsuarioEstado.Inactivo },
            actorUsuarioId: 1);

        Assert.Equal(UsuarioEstado.Inactivo, dto.Estado);
        var vivo = await db.RefreshTokens.FirstAsync(t => t.Token == "vivo");
        var vencido = await db.RefreshTokens.FirstAsync(t => t.Token == "vencido");
        var revocado = await db.RefreshTokens.FirstAsync(t => t.Token == "ya-revocado");
        Assert.NotNull(vivo.RevokedAt);
        Assert.Null(vencido.RevokedAt);
        Assert.Equal(yaRevocado, revocado.RevokedAt);
    }

    [Fact]
    public async Task CambiarEstado_Bloqueado_400()
    {
        var (service, db, _, admin, _, _, _) = CreateSut();
        var created = await service.CreateAsync(new CreateUsuarioRequest
        {
            Nombre = "Ana",
            Email = "bloq@test.local",
            Password = "ClaveSegura1",
            RolId = admin.Id
        });
        await service.CreateAsync(new CreateUsuarioRequest
        {
            Nombre = "Otro",
            Email = "otro2@test.local",
            Password = "ClaveSegura1",
            RolId = admin.Id
        });

        var ex = await Assert.ThrowsAsync<AppException>(() => service.CambiarEstadoAsync(
            created.Id,
            new CambiarEstadoUsuarioRequest { Estado = UsuarioEstado.Bloqueado },
            actorUsuarioId: 999));

        Assert.Equal(400, ex.StatusCode);
        var stored = await db.Usuarios.FirstAsync(u => u.Id == created.Id);
        Assert.Equal(UsuarioEstado.Activo, stored.Estado);
    }

    [Fact]
    public async Task Update_UltimoAdmin_CambioDeRol_400()
    {
        var (service, db, _, admin, empleadoRol, _, puesto) = CreateSut();
        var unico = await service.CreateAsync(new CreateUsuarioRequest
        {
            Nombre = "Unico",
            Email = "rol@test.local",
            Password = "ClaveSegura1",
            RolId = admin.Id
        });

        var ex = await Assert.ThrowsAsync<AppException>(() => service.UpdateAsync(unico.Id, new UpdateUsuarioRequest
        {
            Nombre = "Unico",
            Email = "rol@test.local",
            RolId = empleadoRol.Id,
            PuestoId = puesto.Id,
            TarifaHora = 2500m
        }));

        Assert.Equal(400, ex.StatusCode);
        var stored = await db.Usuarios.FirstAsync(u => u.Id == unico.Id);
        Assert.Equal(admin.Id, stored.RolId);
    }

    [Fact]
    public async Task List_FiltraPorTextoRolYEstado()
    {
        var (service, _, _, admin, empleadoRol, _, puesto) = CreateSut();
        await service.CreateAsync(new CreateUsuarioRequest
        {
            Nombre = "Ana Admin",
            Email = "ana.admin@test.local",
            Password = "ClaveSegura1",
            RolId = admin.Id
        });
        var empleado = await service.CreateAsync(AltaEmpleado("Beto", "beto@test.local", empleadoRol.Id, puesto.Id));
        await service.CambiarEstadoAsync(
            empleado.Id,
            new CambiarEstadoUsuarioRequest { Estado = UsuarioEstado.Inactivo },
            actorUsuarioId: 999);

        var porRol = await service.ListAsync(new UsuarioFilterQuery { Rol = "empleado" });
        Assert.Single(porRol);
        Assert.Equal("beto@test.local", porRol[0].Email);

        var porEstado = await service.ListAsync(new UsuarioFilterQuery { Estado = UsuarioEstado.Activo });
        Assert.DoesNotContain(porEstado, u => u.Id == empleado.Id);

        var porTexto = await service.ListAsync(new UsuarioFilterQuery { Q = "ANA.ADMIN" });
        Assert.Single(porTexto);
        Assert.Equal(RolesSistema.Admin, porTexto[0].RolNombre);
    }

    [Fact]
    public async Task Create_RolEmpleado_CreaFichaVinculada_MismaTx()
    {
        var (service, db, _, _, empleadoRol, _, puesto) = CreateSut();

        var dto = await service.CreateAsync(AltaEmpleado(
            "Ana Lopez",
            "ana.emp@test.local",
            empleadoRol.Id,
            puesto.Id,
            2500m,
            telefono: "111"));

        var ficha = Assert.Single(db.Empleados);
        Assert.Equal(dto.Id, ficha.UsuarioId);
        Assert.Equal("Ana Lopez", ficha.Nombre);
        Assert.Equal(puesto.Id, ficha.PuestoId);
        Assert.Equal(2500m, ficha.TarifaHora);
        Assert.Equal("111", ficha.Telefono);
        Assert.True(ficha.Activo);
        Assert.Equal(0m, ficha.HorasTrabajadas);
    }

    [Fact]
    public async Task Create_RolEmpleado_Incompleto_NoCreaUsuario()
    {
        var (service, db, _, _, empleadoRol, _, _) = CreateSut();

        var ex = await Assert.ThrowsAsync<AppException>(() => service.CreateAsync(new CreateUsuarioRequest
        {
            Nombre = "Sin Ficha",
            Email = "sinficha@test.local",
            Password = "ClaveSegura1",
            RolId = empleadoRol.Id
        }));

        Assert.Equal(400, ex.StatusCode);
        Assert.Equal(0, await db.Usuarios.CountAsync());
        Assert.Equal(0, await db.Empleados.CountAsync());
    }

    [Fact]
    public async Task Create_Admin_NoCreaFicha()
    {
        var (service, db, _, admin, _, _, _) = CreateSut();
        await service.CreateAsync(new CreateUsuarioRequest
        {
            Nombre = "Admin Uno",
            Email = "admin.uno@test.local",
            Password = "ClaveSegura1",
            RolId = admin.Id
        });
        Assert.Equal(0, await db.Empleados.CountAsync());
    }

    [Fact]
    public async Task Create_Admin_ConDatosFicha_400()
    {
        var (service, db, _, admin, _, _, puesto) = CreateSut();
        var ex = await Assert.ThrowsAsync<AppException>(() => service.CreateAsync(new CreateUsuarioRequest
        {
            Nombre = "Admin Dos",
            Email = "admin.dos@test.local",
            Password = "ClaveSegura1",
            RolId = admin.Id,
            PuestoId = puesto.Id,
            TarifaHora = 2500m
        }));
        Assert.Equal(400, ex.StatusCode);
        Assert.Equal(0, await db.Usuarios.CountAsync());
    }

    [Fact]
    public async Task Update_Promocion_SinTarifa_NoCambiaRol()
    {
        var (service, db, _, _, empleadoRol, clienteRol, puesto) = CreateSut();
        var created = await service.CreateAsync(new CreateUsuarioRequest
        {
            Nombre = "Cliente Uno",
            Email = "cli.promo@test.local",
            Password = "ClaveSegura1",
            RolId = clienteRol.Id
        });

        var ex = await Assert.ThrowsAsync<AppException>(() => service.UpdateAsync(created.Id, new UpdateUsuarioRequest
        {
            Nombre = "Cliente Uno",
            Email = "cli.promo@test.local",
            RolId = empleadoRol.Id,
            PuestoId = puesto.Id
        }));

        Assert.Equal(400, ex.StatusCode);
        var stored = await db.Usuarios.FirstAsync(u => u.Id == created.Id);
        Assert.Equal(clienteRol.Id, stored.RolId);
        Assert.Equal(0, await db.Empleados.CountAsync());
    }

    [Fact]
    public async Task Update_Promocion_VinculaFichaSinUsuario_ConservaHoras()
    {
        var (service, db, _, admin, empleadoRol, _, puesto) = CreateSut();
        var created = await service.CreateAsync(new CreateUsuarioRequest
        {
            Nombre = "Admin Tres",
            Email = "admin.tres@test.local",
            Password = "ClaveSegura1",
            RolId = admin.Id
        });
        await service.CreateAsync(new CreateUsuarioRequest
        {
            Nombre = "Otro Admin",
            Email = "otro.admin3@test.local",
            Password = "ClaveSegura1",
            RolId = admin.Id
        });

        var legado = new Empleado
        {
            Nombre = "Ficha Vieja",
            TarifaHora = 1000m,
            HorasTrabajadas = 12.5m,
            UsuarioId = null,
            Activo = true
        };
        db.Empleados.Add(legado);
        db.Fichajes.Add(new Fichaje
        {
            Empleado = legado,
            EntradaUtc = DateTime.UtcNow.AddHours(-3),
            SalidaUtc = DateTime.UtcNow.AddHours(-1),
            Horas = 2m,
            Tipo = FichajeTipo.Reloj
        });
        await db.SaveChangesAsync();

        var updated = await service.UpdateAsync(created.Id, new UpdateUsuarioRequest
        {
            Nombre = "Admin Tres",
            Email = "admin.tres@test.local",
            RolId = empleadoRol.Id,
            PuestoId = puesto.Id,
            TarifaHora = 2700m,
            Telefono = "999",
            EmpleadoId = legado.Id
        });

        Assert.Equal(RolesSistema.Empleado, updated.RolNombre);
        var ficha = await db.Empleados.SingleAsync();
        Assert.Equal(legado.Id, ficha.Id);
        Assert.Equal(created.Id, ficha.UsuarioId);
        Assert.Equal("Admin Tres", ficha.Nombre);
        Assert.Equal(12.5m, ficha.HorasTrabajadas);
        Assert.Equal(puesto.Id, ficha.PuestoId);
        Assert.Equal(2700m, ficha.TarifaHora);
        Assert.Equal("999", ficha.Telefono);
        Assert.Equal(1, await db.Fichajes.CountAsync());
    }

    [Fact]
    public async Task Update_EmpleadoYaConFicha_PisaFichaAlEditarNombre()
    {
        var (service, db, _, _, empleadoRol, _, puesto) = CreateSut();
        var created = await service.CreateAsync(AltaEmpleado(
            "Nombre Uno",
            "nombre.uno@test.local",
            empleadoRol.Id,
            puesto.Id,
            2500m,
            telefono: "123"));

        await service.UpdateAsync(created.Id, new UpdateUsuarioRequest
        {
            Nombre = "Nombre Dos",
            Email = "nombre.uno@test.local",
            RolId = empleadoRol.Id
        });

        var ficha = await db.Empleados.SingleAsync();
        Assert.Equal("Nombre Dos", ficha.Nombre);
        Assert.Equal(2500m, ficha.TarifaHora);
        Assert.Equal("123", ficha.Telefono);
        Assert.Equal(created.Id, ficha.UsuarioId);
    }

    [Fact]
    public async Task Update_EmpleadoYaConFicha_SoloEmail_AlineaNombreDeFicha()
    {
        var (service, db, _, _, empleadoRol, _, puesto) = CreateSut();
        var created = await service.CreateAsync(AltaEmpleado(
            "Nombre Uno",
            "nombre.email@test.local",
            empleadoRol.Id,
            puesto.Id));

        var ficha = await db.Empleados.SingleAsync();
        ficha.Nombre = "Nombre Historico";
        await db.SaveChangesAsync();

        await service.UpdateAsync(created.Id, new UpdateUsuarioRequest
        {
            Nombre = "Nombre Uno",
            Email = "nombre.email.nuevo@test.local",
            RolId = empleadoRol.Id
        });

        ficha = await db.Empleados.SingleAsync();
        Assert.Equal("Nombre Uno", ficha.Nombre);
        Assert.Equal(created.Id, ficha.UsuarioId);
    }
}
