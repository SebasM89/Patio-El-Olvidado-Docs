using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using PatioElOlvidado.Application.Interfaces;
using PatioElOlvidado.Domain.Entities;
using PatioElOlvidado.Domain.Enums;

namespace PatioElOlvidado.Infrastructure.Persistence;

public static class DbSeeder
{
    public const string DevAdminEmail = "admin@patioelolvidado.local";
    public const string DevAdminPassword = "Admin123!";
    public const string DevEmpleadoEmail = "empleado@patioelolvidado.local";
    public const string DevEmpleadoPassword = "Empleado123!";
    public const string DevClienteEmail = "cliente@patioelolvidado.local";
    public const string DevClientePassword = "Cliente123!";

    public static async Task SeedAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("DbSeeder");
        var env = scope.ServiceProvider.GetRequiredService<IHostEnvironment>();
        var config = scope.ServiceProvider.GetRequiredService<IConfiguration>();

        await db.Database.EnsureCreatedAsync();

        // EnsureCreated no altera BD ya existente: crear Productos / Pedidos si faltan
        if (db.Database.IsSqlServer())
        {
            // Usuarios ya existe: checks, índices, default IntentosFallidos y columnas Google auth. No recrear UX_Usuarios_Email.
            await db.Database.ExecuteSqlRawAsync("""
                IF OBJECT_ID(N'dbo.Usuarios', N'U') IS NOT NULL
                BEGIN
                    IF NOT EXISTS (
                        SELECT 1 FROM sys.check_constraints
                        WHERE name = N'CK_Usuarios_Estado'
                          AND parent_object_id = OBJECT_ID(N'dbo.Usuarios'))
                        ALTER TABLE [dbo].[Usuarios] ADD CONSTRAINT [CK_Usuarios_Estado]
                            CHECK ([Estado] IN (N'Activo', N'Inactivo', N'Bloqueado'));

                    IF NOT EXISTS (
                        SELECT 1 FROM sys.indexes
                        WHERE name = N'IX_Usuarios_RolId'
                          AND object_id = OBJECT_ID(N'dbo.Usuarios'))
                        CREATE INDEX [IX_Usuarios_RolId] ON [dbo].[Usuarios]([RolId]);

                    IF NOT EXISTS (
                        SELECT 1 FROM sys.indexes
                        WHERE name = N'IX_Usuarios_Estado'
                          AND object_id = OBJECT_ID(N'dbo.Usuarios'))
                        CREATE INDEX [IX_Usuarios_Estado] ON [dbo].[Usuarios]([Estado]);

                    IF COL_LENGTH(N'dbo.Usuarios', N'GoogleSub') IS NULL
                        ALTER TABLE [dbo].[Usuarios] ADD [GoogleSub] NVARCHAR(128) NULL;

                    IF COL_LENGTH(N'dbo.Usuarios', N'AuthProvider') IS NULL
                        ALTER TABLE [dbo].[Usuarios] ADD [AuthProvider] NVARCHAR(20) NOT NULL
                            CONSTRAINT [DF_Usuarios_AuthProvider] DEFAULT (N'Local');

                    IF COL_LENGTH(N'dbo.Usuarios', N'AuthProvider') IS NOT NULL
                        EXEC(N'
                            UPDATE [dbo].[Usuarios]
                            SET [AuthProvider] = N''Local''
                            WHERE [GoogleSub] IS NULL AND [AuthProvider] <> N''Local'';
                        ');

                    IF EXISTS (
                        SELECT 1 FROM sys.columns
                        WHERE object_id = OBJECT_ID(N'dbo.Usuarios')
                          AND name = N'PasswordHash'
                          AND is_nullable = 0)
                        ALTER TABLE [dbo].[Usuarios] ALTER COLUMN [PasswordHash] NVARCHAR(255) NULL;

                    IF COL_LENGTH(N'dbo.Usuarios', N'AuthProvider') IS NOT NULL
                       AND NOT EXISTS (
                            SELECT 1 FROM sys.check_constraints
                            WHERE name = N'CK_Usuarios_AuthProvider'
                              AND parent_object_id = OBJECT_ID(N'dbo.Usuarios'))
                        EXEC(N'
                            ALTER TABLE [dbo].[Usuarios] ADD CONSTRAINT [CK_Usuarios_AuthProvider]
                                CHECK ([AuthProvider] IN (N''Local'', N''Google'', N''LocalAndGoogle''));
                        ');

                    IF COL_LENGTH(N'dbo.Usuarios', N'AuthProvider') IS NOT NULL
                       AND NOT EXISTS (
                            SELECT 1 FROM sys.check_constraints
                            WHERE name = N'CK_Usuarios_Password_PorProvider'
                              AND parent_object_id = OBJECT_ID(N'dbo.Usuarios'))
                        EXEC(N'
                            ALTER TABLE [dbo].[Usuarios] ADD CONSTRAINT [CK_Usuarios_Password_PorProvider]
                                CHECK ([AuthProvider] NOT IN (N''Local'', N''LocalAndGoogle'') OR [PasswordHash] IS NOT NULL);
                        ');

                    IF COL_LENGTH(N'dbo.Usuarios', N'GoogleSub') IS NOT NULL
                       AND NOT EXISTS (
                            SELECT 1 FROM sys.indexes
                            WHERE name = N'UX_Usuarios_GoogleSub'
                              AND object_id = OBJECT_ID(N'dbo.Usuarios'))
                        EXEC(N'
                            CREATE UNIQUE INDEX [UX_Usuarios_GoogleSub]
                                ON [dbo].[Usuarios]([GoogleSub]) WHERE [GoogleSub] IS NOT NULL;
                        ');

                    -- EnsureCreated / BD previa: IntentosFallidos NOT NULL sin DEFAULT.
                    -- EF omite 0 (CLR default) si HasDefaultValue; sin DEFAULT el INSERT manda NULL.
                    IF COL_LENGTH(N'dbo.Usuarios', N'IntentosFallidos') IS NOT NULL
                    BEGIN
                        UPDATE [dbo].[Usuarios]
                        SET [IntentosFallidos] = 0
                        WHERE [IntentosFallidos] IS NULL;

                        IF NOT EXISTS (
                            SELECT 1
                            FROM sys.default_constraints dc
                            INNER JOIN sys.columns c
                                ON c.object_id = dc.parent_object_id
                               AND c.column_id = dc.parent_column_id
                            WHERE dc.parent_object_id = OBJECT_ID(N'dbo.Usuarios')
                              AND c.name = N'IntentosFallidos')
                           AND NOT EXISTS (
                                SELECT 1 FROM sys.default_constraints
                                WHERE name = N'DF_Usuarios_Intentos')
                            ALTER TABLE [dbo].[Usuarios]
                                ADD CONSTRAINT [DF_Usuarios_Intentos] DEFAULT (0) FOR [IntentosFallidos];
                    END
                END
                """);

            await db.Database.ExecuteSqlRawAsync("""
                IF OBJECT_ID(N'dbo.Productos', N'U') IS NULL
                BEGIN
                    CREATE TABLE [Productos] (
                        [Id] INT NOT NULL IDENTITY(1,1),
                        [Nombre] NVARCHAR(100) NOT NULL,
                        [Descripcion] NVARCHAR(500) NULL,
                        [Precio] DECIMAL(10,2) NOT NULL,
                        [Categoria] NVARCHAR(50) NOT NULL,
                        [Imagen] NVARCHAR(500) NULL,
                        [Etiquetas] NVARCHAR(300) NULL,
                        [Activo] BIT NOT NULL CONSTRAINT [DF_Productos_Activo] DEFAULT (1),
                        CONSTRAINT [PK_Productos] PRIMARY KEY ([Id])
                    );
                    CREATE INDEX [IX_Productos_Categoria] ON [Productos]([Categoria]);
                    CREATE INDEX [IX_Productos_Nombre] ON [Productos]([Nombre]);
                END
                """);

            // Pedidos canónicos; si hay esquema legado (id_pedido), recrear (dev)
            await db.Database.ExecuteSqlRawAsync("""
                IF OBJECT_ID(N'dbo.Pedidos', N'U') IS NOT NULL AND COL_LENGTH(N'dbo.Pedidos', N'Id') IS NULL
                BEGIN
                    IF OBJECT_ID(N'dbo.DetallePedidos', N'U') IS NOT NULL
                        DROP TABLE [DetallePedidos];

                    IF OBJECT_ID(N'dbo.Envios', N'U') IS NOT NULL
                        DROP TABLE [Envios];
                    IF OBJECT_ID(N'dbo.Pagos', N'U') IS NOT NULL
                        DROP TABLE [Pagos];
                    IF OBJECT_ID(N'dbo.HistorialClientes', N'U') IS NOT NULL
                        DROP TABLE [HistorialClientes];

                    DROP TABLE [Pedidos];
                END

                IF OBJECT_ID(N'dbo.DetallePedidos', N'U') IS NOT NULL AND COL_LENGTH(N'dbo.DetallePedidos', N'PedidoId') IS NULL
                    DROP TABLE [DetallePedidos];

                IF OBJECT_ID(N'dbo.Pedidos', N'U') IS NULL
                BEGIN
                    CREATE TABLE [Pedidos] (
                        [Id] INT NOT NULL IDENTITY(1,1),
                        [Tipo] NVARCHAR(20) NOT NULL,
                        [Estado] NVARCHAR(30) NOT NULL,
                        [EstadoAntesDeCobrado] NVARCHAR(30) NULL,
                        [Subtotal] DECIMAL(10,2) NOT NULL,
                        [Total] DECIMAL(10,2) NOT NULL,
                        [ClienteId] INT NULL,
                        [VisitaContabilizada] BIT NOT NULL CONSTRAINT [DF_Pedidos_VisitaContabilizada] DEFAULT (0),
                        [CreadoPorUsuarioId] INT NOT NULL,
                        [FechaCreacion] DATETIME2 NOT NULL CONSTRAINT [DF_Pedidos_Fecha] DEFAULT (SYSUTCDATETIME()),
                        [MesaId] INT NULL,
                        [Personas] INT NULL,
                        CONSTRAINT [PK_Pedidos] PRIMARY KEY ([Id]),
                        CONSTRAINT [FK_Pedidos_Usuarios] FOREIGN KEY ([CreadoPorUsuarioId]) REFERENCES [Usuarios]([Id]),
                        CONSTRAINT [CK_Pedidos_Estado] CHECK ([Estado] IN (N'EnPreparacion', N'Listo', N'Entregado', N'Cobrado', N'Cancelado')),
                        CONSTRAINT [CK_Pedidos_EstadoAntesDeCobrado] CHECK ([EstadoAntesDeCobrado] IS NULL OR [EstadoAntesDeCobrado] IN (N'EnPreparacion', N'Listo', N'Entregado')),
                        CONSTRAINT [CK_Pedidos_MesaPorTipo] CHECK (([Tipo] = N'ParaLlevar' AND [MesaId] IS NULL) OR ([Tipo] = N'Local')),
                        CONSTRAINT [CK_Pedidos_Personas] CHECK ([Personas] IS NULL OR ([Personas] >= 1 AND [Personas] <= 100)),
                        CONSTRAINT [CK_Pedidos_PersonasPorTipo] CHECK (([Tipo] = N'ParaLlevar' AND [Personas] IS NULL) OR ([Tipo] = N'Local'))
                    );
                    CREATE INDEX [IX_Pedidos_Estado] ON [Pedidos]([Estado]);
                    CREATE INDEX [IX_Pedidos_FechaCreacion] ON [Pedidos]([FechaCreacion]);
                END

                IF OBJECT_ID(N'dbo.DetallePedidos', N'U') IS NULL
                BEGIN
                    CREATE TABLE [DetallePedidos] (
                        [Id] INT NOT NULL IDENTITY(1,1),
                        [PedidoId] INT NOT NULL,
                        [ProductoId] INT NOT NULL,
                        [Cantidad] INT NOT NULL,
                        [PrecioUnitario] DECIMAL(10,2) NOT NULL,
                        CONSTRAINT [PK_DetallePedidos] PRIMARY KEY ([Id]),
                        CONSTRAINT [FK_DetallePedidos_Pedidos] FOREIGN KEY ([PedidoId]) REFERENCES [Pedidos]([Id]) ON DELETE CASCADE,
                        CONSTRAINT [FK_DetallePedidos_Productos] FOREIGN KEY ([ProductoId]) REFERENCES [Productos]([Id]),
                        CONSTRAINT [CK_DetallePedidos_Cantidad] CHECK ([Cantidad] > 0)
                    );
                END
                """);

            // Caja / Pagos canónicos; si hay esquema legado (id_caja / id_pago), recrear (dev)
            await db.Database.ExecuteSqlRawAsync("""
                IF OBJECT_ID(N'dbo.Caja', N'U') IS NOT NULL AND COL_LENGTH(N'dbo.Caja', N'Id') IS NULL
                BEGIN
                    IF OBJECT_ID(N'dbo.Pagos', N'U') IS NOT NULL
                        DROP TABLE [Pagos];
                    DROP TABLE [Caja];
                END

                IF OBJECT_ID(N'dbo.Pagos', N'U') IS NOT NULL AND COL_LENGTH(N'dbo.Pagos', N'Id') IS NULL
                    DROP TABLE [Pagos];

                IF OBJECT_ID(N'dbo.Caja', N'U') IS NULL
                BEGIN
                    CREATE TABLE [Caja] (
                        [Id] INT NOT NULL IDENTITY(1,1),
                        [Fecha] DATE NOT NULL,
                        [TotalEfectivo] DECIMAL(10,2) NOT NULL CONSTRAINT [DF_Caja_Efectivo] DEFAULT (0),
                        [TotalTarjeta] DECIMAL(10,2) NOT NULL CONSTRAINT [DF_Caja_Tarjeta] DEFAULT (0),
                        [TotalTransferencia] DECIMAL(10,2) NOT NULL CONSTRAINT [DF_Caja_Transferencia] DEFAULT (0),
                        CONSTRAINT [PK_Caja] PRIMARY KEY ([Id])
                    );
                    CREATE UNIQUE INDEX [IX_Caja_Fecha] ON [Caja]([Fecha]);
                END

                IF OBJECT_ID(N'dbo.Pagos', N'U') IS NULL
                BEGIN
                    CREATE TABLE [Pagos] (
                        [Id] INT NOT NULL IDENTITY(1,1),
                        [PedidoId] INT NOT NULL,
                        [Metodo] NVARCHAR(30) NOT NULL,
                        [Estado] NVARCHAR(30) NOT NULL,
                        [Monto] DECIMAL(10,2) NOT NULL,
                        [FechaPago] DATETIME2 NOT NULL CONSTRAINT [DF_Pagos_Fecha] DEFAULT (SYSUTCDATETIME()),
                        [CajaId] INT NOT NULL,
                        CONSTRAINT [PK_Pagos] PRIMARY KEY ([Id]),
                        CONSTRAINT [FK_Pagos_Pedidos] FOREIGN KEY ([PedidoId]) REFERENCES [Pedidos]([Id]),
                        CONSTRAINT [FK_Pagos_Caja] FOREIGN KEY ([CajaId]) REFERENCES [Caja]([Id]),
                        CONSTRAINT [CK_Pagos_Monto] CHECK ([Monto] > 0)
                    );
                    CREATE INDEX [IX_Pagos_PedidoId] ON [Pagos]([PedidoId]);
                END
                """);

            // Clientes canónicos (RF-05) + VisitaContabilizada + FK Pedidos→Clientes
            await db.Database.ExecuteSqlRawAsync("""
                IF OBJECT_ID(N'dbo.Clientes', N'U') IS NOT NULL AND COL_LENGTH(N'dbo.Clientes', N'Id') IS NULL
                BEGIN
                    IF OBJECT_ID(N'dbo.HistorialClientes', N'U') IS NOT NULL
                        DROP TABLE [HistorialClientes];

                    IF OBJECT_ID(N'dbo.Reservaciones', N'U') IS NOT NULL
                        DROP TABLE [Reservaciones];

                    DROP TABLE [Clientes];
                END

                IF OBJECT_ID(N'dbo.Clientes', N'U') IS NULL
                BEGIN
                    CREATE TABLE [Clientes] (
                        [Id] INT NOT NULL IDENTITY(1,1),
                        [Nombre] NVARCHAR(100) NOT NULL,
                        [Telefono] NVARCHAR(30) NOT NULL,
                        [Email] NVARCHAR(150) NULL,
                        [Visitas] INT NOT NULL CONSTRAINT [DF_Clientes_Visitas] DEFAULT (0),
                        [UsuarioId] INT NULL,
                        [Activo] BIT NOT NULL CONSTRAINT [DF_Clientes_Activo] DEFAULT (1),
                        CONSTRAINT [PK_Clientes] PRIMARY KEY ([Id]),
                        CONSTRAINT [FK_Clientes_Usuarios] FOREIGN KEY ([UsuarioId]) REFERENCES [Usuarios]([Id]) ON DELETE SET NULL,
                        CONSTRAINT [CK_Clientes_Visitas] CHECK ([Visitas] >= 0)
                    );
                    CREATE INDEX [IX_Clientes_Telefono] ON [Clientes]([Telefono]);
                    CREATE UNIQUE INDEX [IX_Clientes_Email] ON [Clientes]([Email]) WHERE [Email] IS NOT NULL;
                    CREATE UNIQUE INDEX [IX_Clientes_UsuarioId] ON [Clientes]([UsuarioId]) WHERE [UsuarioId] IS NOT NULL;
                END

                IF OBJECT_ID(N'dbo.Pedidos', N'U') IS NOT NULL AND COL_LENGTH(N'dbo.Pedidos', N'VisitaContabilizada') IS NULL
                BEGIN
                    ALTER TABLE [Pedidos] ADD [VisitaContabilizada] BIT NOT NULL
                        CONSTRAINT [DF_Pedidos_VisitaContabilizada] DEFAULT (0);
                END

                -- Pedidos.Estado Cobrado + EstadoAntesDeCobrado. Orden: columna → backfill → CHECK.
                -- No borra pedidos ni pagos. Idempotente si Development ya existe.
                IF OBJECT_ID(N'dbo.Pedidos', N'U') IS NOT NULL
                   AND COL_LENGTH(N'dbo.Pedidos', N'EstadoAntesDeCobrado') IS NULL
                    ALTER TABLE [dbo].[Pedidos] ADD [EstadoAntesDeCobrado] NVARCHAR(30) NULL;

                IF OBJECT_ID(N'dbo.Pedidos', N'U') IS NOT NULL
                   AND COL_LENGTH(N'dbo.Pedidos', N'EstadoAntesDeCobrado') IS NOT NULL
                   AND OBJECT_ID(N'dbo.Pagos', N'U') IS NOT NULL
                    EXEC(N'
                        UPDATE p
                        SET p.[EstadoAntesDeCobrado] = p.[Estado],
                            p.[Estado] = N''Cobrado''
                        FROM [dbo].[Pedidos] p
                        WHERE p.[Estado] IN (N''Listo'', N''Entregado'')
                          AND (p.[Total] - ISNULL((
                                SELECT SUM(pg.[Monto])
                                FROM [dbo].[Pagos] pg
                                WHERE pg.[PedidoId] = p.[Id]
                                  AND pg.[Estado] = N''Completado''
                              ), 0)) <= 0.01;
                    ');

                IF OBJECT_ID(N'dbo.Pedidos', N'U') IS NOT NULL
                   AND COL_LENGTH(N'dbo.Pedidos', N'EstadoAntesDeCobrado') IS NOT NULL
                   AND EXISTS (
                        SELECT 1 FROM sys.check_constraints
                        WHERE name = N'CK_Pedidos_EstadoAntesDeCobrado'
                          AND parent_object_id = OBJECT_ID(N'dbo.Pedidos')
                          AND definition NOT LIKE N'%EnPreparacion%')
                    ALTER TABLE [dbo].[Pedidos] DROP CONSTRAINT [CK_Pedidos_EstadoAntesDeCobrado];

                IF OBJECT_ID(N'dbo.Pedidos', N'U') IS NOT NULL
                   AND COL_LENGTH(N'dbo.Pedidos', N'EstadoAntesDeCobrado') IS NOT NULL
                   AND NOT EXISTS (
                        SELECT 1 FROM sys.check_constraints
                        WHERE name = N'CK_Pedidos_EstadoAntesDeCobrado'
                          AND parent_object_id = OBJECT_ID(N'dbo.Pedidos'))
                    EXEC(N'
                        ALTER TABLE [dbo].[Pedidos] WITH CHECK
                        ADD CONSTRAINT [CK_Pedidos_EstadoAntesDeCobrado]
                            CHECK ([EstadoAntesDeCobrado] IS NULL OR [EstadoAntesDeCobrado] IN (N''EnPreparacion'', N''Listo'', N''Entregado''));
                    ');

                IF OBJECT_ID(N'dbo.Pedidos', N'U') IS NOT NULL
                   AND NOT EXISTS (
                        SELECT 1 FROM sys.check_constraints
                        WHERE name = N'CK_Pedidos_Estado'
                          AND parent_object_id = OBJECT_ID(N'dbo.Pedidos'))
                    EXEC(N'
                        ALTER TABLE [dbo].[Pedidos] WITH CHECK
                        ADD CONSTRAINT [CK_Pedidos_Estado]
                            CHECK ([Estado] IN (N''EnPreparacion'', N''Listo'', N''Entregado'', N''Cobrado'', N''Cancelado''));
                    ');

                IF OBJECT_ID(N'dbo.Pedidos', N'U') IS NOT NULL
                   AND OBJECT_ID(N'dbo.Clientes', N'U') IS NOT NULL
                   AND OBJECT_ID(N'dbo.FK_Pedidos_Clientes', N'F') IS NULL
                   AND OBJECT_ID(N'dbo.FK_Pedidos_Clientes_ClienteId', N'F') IS NULL
                BEGIN
                    UPDATE [Pedidos]
                    SET [ClienteId] = NULL
                    WHERE [ClienteId] IS NOT NULL
                      AND NOT EXISTS (SELECT 1 FROM [Clientes] c WHERE c.[Id] = [Pedidos].[ClienteId]);

                    ALTER TABLE [Pedidos] WITH CHECK
                    ADD CONSTRAINT [FK_Pedidos_Clientes]
                        FOREIGN KEY ([ClienteId]) REFERENCES [Clientes]([Id]) ON DELETE SET NULL;

                    IF NOT EXISTS (
                        SELECT 1 FROM sys.indexes
                        WHERE name = N'IX_Pedidos_ClienteId' AND object_id = OBJECT_ID(N'dbo.Pedidos'))
                        CREATE INDEX [IX_Pedidos_ClienteId] ON [Pedidos]([ClienteId]);
                END

                -- HistorialClientes legado: no usar en EF; fuente de verdad = Pedidos.ClienteId
                IF OBJECT_ID(N'dbo.HistorialClientes', N'U') IS NOT NULL
                   AND COL_LENGTH(N'dbo.HistorialClientes', N'id_cliente') IS NOT NULL
                   AND COL_LENGTH(N'dbo.Clientes', N'Id') IS NOT NULL
                   AND COL_LENGTH(N'dbo.Clientes', N'id_cliente') IS NULL
                BEGIN
                    -- Esquema Clientes ya canónico: historial legado incompatible → deprecar tabla
                    DROP TABLE [HistorialClientes];
                END

                -- Puestos: catálogo fijo. Semilla idempotente por Nombre. Sin Activo ni ABM.
                IF OBJECT_ID(N'dbo.Puestos', N'U') IS NULL
                BEGIN
                    CREATE TABLE [Puestos] (
                        [Id] INT NOT NULL IDENTITY(1,1),
                        [Nombre] NVARCHAR(100) NOT NULL,
                        CONSTRAINT [PK_Puestos] PRIMARY KEY ([Id])
                    );
                END

                IF OBJECT_ID(N'dbo.Puestos', N'U') IS NOT NULL
                   AND NOT EXISTS (
                        SELECT 1 FROM sys.indexes
                        WHERE name = N'UX_Puestos_Nombre'
                          AND object_id = OBJECT_ID(N'dbo.Puestos'))
                    CREATE UNIQUE INDEX [UX_Puestos_Nombre] ON [Puestos]([Nombre]);

                IF OBJECT_ID(N'dbo.Puestos', N'U') IS NOT NULL
                BEGIN
                    INSERT INTO [Puestos] ([Nombre])
                    SELECT v.[Nombre]
                    FROM (VALUES
                        (N'Mozo'),
                        (N'Moza'),
                        (N'Cocinero'),
                        (N'Cajera'),
                        (N'Cocinera'),
                        (N'Bachero'),
                        (N'Encargado'),
                        (N'Pastelera'),
                        (N'Ayudante de cocina')
                    ) AS v([Nombre])
                    WHERE NOT EXISTS (
                        SELECT 1 FROM [Puestos] p WHERE p.[Nombre] = v.[Nombre]);
                END

                -- Empleados canónicos (RF-06): reemplaza legado snake_case + Turnos
                IF OBJECT_ID(N'dbo.Empleados', N'U') IS NOT NULL AND COL_LENGTH(N'dbo.Empleados', N'Id') IS NULL
                BEGIN
                    IF OBJECT_ID(N'dbo.Envios', N'U') IS NOT NULL
                        DROP TABLE [Envios];
                    IF OBJECT_ID(N'dbo.Turnos', N'U') IS NOT NULL
                        DROP TABLE [Turnos];
                    IF OBJECT_ID(N'dbo.Fichajes', N'U') IS NOT NULL
                        DROP TABLE [Fichajes];
                    IF OBJECT_ID(N'dbo.Liquidaciones', N'U') IS NOT NULL
                        DROP TABLE [Liquidaciones];
                    DROP TABLE [Empleados];
                END

                IF OBJECT_ID(N'dbo.Empleados', N'U') IS NULL
                BEGIN
                    CREATE TABLE [Empleados] (
                        [Id] INT NOT NULL IDENTITY(1,1),
                        [Nombre] NVARCHAR(100) NOT NULL,
                        [PuestoId] INT NULL,
                        [Telefono] NVARCHAR(30) NULL,
                        [TarifaHora] DECIMAL(10,2) NOT NULL,
                        [HorasTrabajadas] DECIMAL(10,4) NOT NULL CONSTRAINT [DF_Empleados_Horas] DEFAULT (0),
                        [UsuarioId] INT NULL,
                        [Activo] BIT NOT NULL CONSTRAINT [DF_Empleados_Activo] DEFAULT (1),
                        CONSTRAINT [PK_Empleados] PRIMARY KEY ([Id]),
                        CONSTRAINT [FK_Empleados_Usuarios] FOREIGN KEY ([UsuarioId]) REFERENCES [Usuarios]([Id]) ON DELETE SET NULL,
                        CONSTRAINT [FK_Empleados_Puestos] FOREIGN KEY ([PuestoId]) REFERENCES [Puestos]([Id]) ON DELETE NO ACTION,
                        CONSTRAINT [CK_Empleados_TarifaHora] CHECK ([TarifaHora] > 0),
                        CONSTRAINT [CK_Empleados_HorasTrabajadas] CHECK ([HorasTrabajadas] >= 0)
                    );
                    CREATE INDEX [IX_Empleados_Nombre] ON [Empleados]([Nombre]);
                    CREATE UNIQUE INDEX [IX_Empleados_UsuarioId] ON [Empleados]([UsuarioId]) WHERE [UsuarioId] IS NOT NULL;
                    CREATE INDEX [IX_Empleados_PuestoId] ON [Empleados]([PuestoId]);
                END

                IF OBJECT_ID(N'dbo.Fichajes', N'U') IS NULL
                BEGIN
                    CREATE TABLE [Fichajes] (
                        [Id] INT NOT NULL IDENTITY(1,1),
                        [EmpleadoId] INT NOT NULL,
                        [EntradaUtc] DATETIME2 NOT NULL,
                        [SalidaUtc] DATETIME2 NULL,
                        [Horas] DECIMAL(10,4) NULL,
                        [Tipo] NVARCHAR(10) NOT NULL CONSTRAINT [DF_Fichajes_Tipo] DEFAULT (N'Reloj'),
                        CONSTRAINT [PK_Fichajes] PRIMARY KEY ([Id]),
                        CONSTRAINT [FK_Fichajes_Empleados] FOREIGN KEY ([EmpleadoId]) REFERENCES [Empleados]([Id]),
                        CONSTRAINT [CK_Fichajes_Tipo] CHECK ([Tipo] IN (N'Reloj', N'Manual')),
                        CONSTRAINT [CK_Fichajes_ManualCerrado] CHECK ([Tipo] <> N'Manual' OR ([SalidaUtc] IS NOT NULL AND [Horas] IS NOT NULL AND [Horas] > 0))
                    );
                    CREATE INDEX [IX_Fichajes_EmpleadoId] ON [Fichajes]([EmpleadoId]);
                    CREATE INDEX [IX_Fichajes_EntradaUtc] ON [Fichajes]([EntradaUtc]);
                END

                -- Fichajes.Tipo: patch idempotente. Filas actuales = Reloj. No borra fichajes.
                IF OBJECT_ID(N'dbo.Fichajes', N'U') IS NOT NULL
                   AND COL_LENGTH(N'dbo.Fichajes', N'Tipo') IS NULL
                    ALTER TABLE [dbo].[Fichajes] ADD [Tipo] NVARCHAR(10) NOT NULL
                        CONSTRAINT [DF_Fichajes_Tipo] DEFAULT (N'Reloj');

                IF OBJECT_ID(N'dbo.Fichajes', N'U') IS NOT NULL
                   AND COL_LENGTH(N'dbo.Fichajes', N'Tipo') IS NOT NULL
                    EXEC(N'
                        UPDATE [dbo].[Fichajes]
                        SET [Tipo] = N''Reloj''
                        WHERE [Tipo] IS NULL OR LTRIM(RTRIM([Tipo])) = N'''';
                    ');

                IF OBJECT_ID(N'dbo.Fichajes', N'U') IS NOT NULL
                   AND COL_LENGTH(N'dbo.Fichajes', N'Tipo') IS NOT NULL
                   AND NOT EXISTS (
                        SELECT 1
                        FROM sys.default_constraints dc
                        INNER JOIN sys.columns c
                            ON dc.parent_object_id = c.object_id
                           AND dc.parent_column_id = c.column_id
                        WHERE dc.parent_object_id = OBJECT_ID(N'dbo.Fichajes')
                          AND c.name = N'Tipo')
                    EXEC(N'
                        ALTER TABLE [dbo].[Fichajes] ADD CONSTRAINT [DF_Fichajes_Tipo]
                            DEFAULT (N''Reloj'') FOR [Tipo];
                    ');

                IF OBJECT_ID(N'dbo.Fichajes', N'U') IS NOT NULL
                   AND COL_LENGTH(N'dbo.Fichajes', N'Tipo') IS NOT NULL
                   AND NOT EXISTS (
                        SELECT 1 FROM sys.check_constraints
                        WHERE name = N'CK_Fichajes_Tipo'
                          AND parent_object_id = OBJECT_ID(N'dbo.Fichajes'))
                    EXEC(N'
                        ALTER TABLE [dbo].[Fichajes] ADD CONSTRAINT [CK_Fichajes_Tipo]
                            CHECK ([Tipo] IN (N''Reloj'', N''Manual''));
                    ');

                IF OBJECT_ID(N'dbo.Fichajes', N'U') IS NOT NULL
                   AND COL_LENGTH(N'dbo.Fichajes', N'Tipo') IS NOT NULL
                   AND NOT EXISTS (
                        SELECT 1 FROM sys.check_constraints
                        WHERE name = N'CK_Fichajes_ManualCerrado'
                          AND parent_object_id = OBJECT_ID(N'dbo.Fichajes'))
                    EXEC(N'
                        ALTER TABLE [dbo].[Fichajes] ADD CONSTRAINT [CK_Fichajes_ManualCerrado]
                            CHECK ([Tipo] <> N''Manual'' OR ([SalidaUtc] IS NOT NULL AND [Horas] IS NOT NULL AND [Horas] > 0));
                    ');

                IF OBJECT_ID(N'dbo.Liquidaciones', N'U') IS NULL
                BEGIN
                    CREATE TABLE [Liquidaciones] (
                        [Id] INT NOT NULL IDENTITY(1,1),
                        [EmpleadoId] INT NOT NULL,
                        [PeriodoDesde] DATE NOT NULL,
                        [PeriodoHasta] DATE NOT NULL,
                        [Horas] DECIMAL(10,4) NOT NULL,
                        [TarifaHoraSnapshot] DECIMAL(10,2) NOT NULL,
                        [Monto] DECIMAL(10,2) NOT NULL,
                        [GeneradaEnUtc] DATETIME2 NOT NULL CONSTRAINT [DF_Liquidaciones_Generada] DEFAULT (SYSUTCDATETIME()),
                        [GeneradaPorUsuarioId] INT NOT NULL,
                        CONSTRAINT [PK_Liquidaciones] PRIMARY KEY ([Id]),
                        CONSTRAINT [FK_Liquidaciones_Empleados] FOREIGN KEY ([EmpleadoId]) REFERENCES [Empleados]([Id]),
                        CONSTRAINT [FK_Liquidaciones_Usuarios] FOREIGN KEY ([GeneradaPorUsuarioId]) REFERENCES [Usuarios]([Id]),
                        CONSTRAINT [CK_Liquidaciones_Horas] CHECK ([Horas] >= 0),
                        CONSTRAINT [CK_Liquidaciones_Monto] CHECK ([Monto] >= 0)
                    );
                    CREATE INDEX [IX_Liquidaciones_EmpleadoId] ON [Liquidaciones]([EmpleadoId]);
                END
                """);

            // Empleados.Puesto (texto) → PuestoId. Backfill y DROP idempotentes. No borra fichas ni fichajes.
            await db.Database.ExecuteSqlRawAsync("""
                IF OBJECT_ID(N'dbo.Puestos', N'U') IS NULL
                BEGIN
                    CREATE TABLE [Puestos] (
                        [Id] INT NOT NULL IDENTITY(1,1),
                        [Nombre] NVARCHAR(100) NOT NULL,
                        CONSTRAINT [PK_Puestos] PRIMARY KEY ([Id])
                    );
                END

                IF OBJECT_ID(N'dbo.Puestos', N'U') IS NOT NULL
                   AND NOT EXISTS (
                        SELECT 1 FROM sys.indexes
                        WHERE name = N'UX_Puestos_Nombre'
                          AND object_id = OBJECT_ID(N'dbo.Puestos'))
                    CREATE UNIQUE INDEX [UX_Puestos_Nombre] ON [Puestos]([Nombre]);

                IF OBJECT_ID(N'dbo.Puestos', N'U') IS NOT NULL
                BEGIN
                    INSERT INTO [Puestos] ([Nombre])
                    SELECT v.[Nombre]
                    FROM (VALUES
                        (N'Mozo'),
                        (N'Moza'),
                        (N'Cocinero'),
                        (N'Cajera'),
                        (N'Cocinera'),
                        (N'Bachero'),
                        (N'Encargado'),
                        (N'Pastelera'),
                        (N'Ayudante de cocina')
                    ) AS v([Nombre])
                    WHERE NOT EXISTS (
                        SELECT 1 FROM [Puestos] p WHERE p.[Nombre] = v.[Nombre]);
                END

                IF OBJECT_ID(N'dbo.Empleados', N'U') IS NOT NULL
                   AND COL_LENGTH(N'dbo.Empleados', N'PuestoId') IS NULL
                    ALTER TABLE [Empleados] ADD [PuestoId] INT NULL;

                IF OBJECT_ID(N'dbo.Empleados', N'U') IS NOT NULL
                   AND OBJECT_ID(N'dbo.Puestos', N'U') IS NOT NULL
                   AND COL_LENGTH(N'dbo.Empleados', N'Puesto') IS NOT NULL
                   AND COL_LENGTH(N'dbo.Empleados', N'PuestoId') IS NOT NULL
                    EXEC(N'
                        INSERT INTO [Puestos] ([Nombre])
                        SELECT DISTINCT LTRIM(RTRIM(e.[Puesto]))
                        FROM [Empleados] e
                        WHERE e.[Puesto] IS NOT NULL
                          AND LTRIM(RTRIM(e.[Puesto])) <> N''''
                          AND NOT EXISTS (
                              SELECT 1 FROM [Puestos] p
                              WHERE p.[Nombre] = LTRIM(RTRIM(e.[Puesto])));

                        UPDATE e
                        SET e.[PuestoId] = p.[Id]
                        FROM [Empleados] e
                        INNER JOIN [Puestos] p
                            ON p.[Nombre] = LTRIM(RTRIM(e.[Puesto]))
                        WHERE e.[Puesto] IS NOT NULL
                          AND LTRIM(RTRIM(e.[Puesto])) <> N'''';

                        UPDATE [Empleados]
                        SET [PuestoId] = NULL
                        WHERE [Puesto] IS NULL
                           OR LTRIM(RTRIM([Puesto])) = N'''';
                    ');

                IF OBJECT_ID(N'dbo.Empleados', N'U') IS NOT NULL
                   AND OBJECT_ID(N'dbo.Puestos', N'U') IS NOT NULL
                   AND COL_LENGTH(N'dbo.Empleados', N'PuestoId') IS NOT NULL
                   AND NOT EXISTS (
                        SELECT 1
                        FROM sys.foreign_keys fk
                        INNER JOIN sys.foreign_key_columns fkc
                            ON fkc.constraint_object_id = fk.object_id
                        INNER JOIN sys.columns c
                            ON c.object_id = fkc.parent_object_id
                           AND c.column_id = fkc.parent_column_id
                        WHERE fk.parent_object_id = OBJECT_ID(N'dbo.Empleados')
                          AND c.name = N'PuestoId')
                    EXEC(N'
                        ALTER TABLE [Empleados] WITH CHECK
                        ADD CONSTRAINT [FK_Empleados_Puestos]
                            FOREIGN KEY ([PuestoId]) REFERENCES [Puestos]([Id]) ON DELETE NO ACTION;
                    ');

                IF OBJECT_ID(N'dbo.Empleados', N'U') IS NOT NULL
                   AND COL_LENGTH(N'dbo.Empleados', N'PuestoId') IS NOT NULL
                   AND NOT EXISTS (
                        SELECT 1 FROM sys.indexes
                        WHERE name = N'IX_Empleados_PuestoId'
                          AND object_id = OBJECT_ID(N'dbo.Empleados'))
                    EXEC(N'
                        CREATE INDEX [IX_Empleados_PuestoId] ON [Empleados]([PuestoId]);
                    ');

                IF OBJECT_ID(N'dbo.Empleados', N'U') IS NOT NULL
                   AND COL_LENGTH(N'dbo.Empleados', N'Puesto') IS NOT NULL
                   AND COL_LENGTH(N'dbo.Empleados', N'PuestoId') IS NOT NULL
                    EXEC(N'
                        IF NOT EXISTS (
                            SELECT 1
                            FROM [Empleados]
                            WHERE [Puesto] IS NOT NULL
                              AND LTRIM(RTRIM([Puesto])) <> N''''
                              AND [PuestoId] IS NULL)
                            ALTER TABLE [Empleados] DROP COLUMN [Puesto];
                    ');

                IF OBJECT_ID(N'dbo.Empleados', N'U') IS NOT NULL
                   AND NOT EXISTS (
                        SELECT 1 FROM sys.check_constraints
                        WHERE name = N'CK_Empleados_TarifaHora'
                          AND parent_object_id = OBJECT_ID(N'dbo.Empleados'))
                    ALTER TABLE [Empleados] ADD CONSTRAINT [CK_Empleados_TarifaHora]
                        CHECK ([TarifaHora] > 0);

                IF OBJECT_ID(N'dbo.Empleados', N'U') IS NOT NULL
                   AND NOT EXISTS (
                        SELECT 1 FROM sys.check_constraints
                        WHERE name = N'CK_Empleados_HorasTrabajadas'
                          AND parent_object_id = OBJECT_ID(N'dbo.Empleados'))
                    ALTER TABLE [Empleados] ADD CONSTRAINT [CK_Empleados_HorasTrabajadas]
                        CHECK ([HorasTrabajadas] >= 0);
                """);

            // Ambientes: catálogo fijo. Semilla por Nombre. Sin Activo, sin ABM, sin ROWVERSION.
            await db.Database.ExecuteSqlRawAsync("""
                IF OBJECT_ID(N'dbo.Ambientes', N'U') IS NULL
                BEGIN
                    CREATE TABLE [Ambientes] (
                        [Id] INT NOT NULL IDENTITY(1,1),
                        [Nombre] NVARCHAR(100) NOT NULL,
                        [CapacidadMaxima] INT NOT NULL,
                        CONSTRAINT [PK_Ambientes] PRIMARY KEY ([Id]),
                        CONSTRAINT [CK_Ambientes_CapacidadMaxima] CHECK ([CapacidadMaxima] = 100)
                    );
                    CREATE UNIQUE INDEX [UX_Ambientes_Nombre] ON [Ambientes]([Nombre]);
                END

                IF OBJECT_ID(N'dbo.Ambientes', N'U') IS NOT NULL
                   AND NOT EXISTS (
                        SELECT 1 FROM sys.indexes
                        WHERE name = N'UX_Ambientes_Nombre'
                          AND object_id = OBJECT_ID(N'dbo.Ambientes'))
                    CREATE UNIQUE INDEX [UX_Ambientes_Nombre] ON [Ambientes]([Nombre]);

                IF OBJECT_ID(N'dbo.Ambientes', N'U') IS NOT NULL
                   AND NOT EXISTS (
                        SELECT 1 FROM sys.check_constraints
                        WHERE name = N'CK_Ambientes_CapacidadMaxima'
                          AND parent_object_id = OBJECT_ID(N'dbo.Ambientes'))
                    ALTER TABLE [Ambientes] ADD CONSTRAINT [CK_Ambientes_CapacidadMaxima]
                        CHECK ([CapacidadMaxima] = 100);

                IF OBJECT_ID(N'dbo.Ambientes', N'U') IS NOT NULL
                BEGIN
                    INSERT INTO [Ambientes] ([Nombre], [CapacidadMaxima])
                    SELECT v.[Nombre], 100
                    FROM (VALUES (N'Ambiente 1'), (N'Ambiente 2')) AS v([Nombre])
                    WHERE NOT EXISTS (
                        SELECT 1 FROM [Ambientes] a WHERE a.[Nombre] = v.[Nombre]);
                END
                """);

            // Mesas / Reservas canónicas (CU08). No mapear Reservaciones legado.
            await db.Database.ExecuteSqlRawAsync("""
                IF OBJECT_ID(N'dbo.Mesas', N'U') IS NOT NULL AND COL_LENGTH(N'dbo.Mesas', N'Id') IS NULL
                BEGIN
                    IF OBJECT_ID(N'dbo.Reservaciones', N'U') IS NOT NULL
                        DROP TABLE [Reservaciones];
                    IF OBJECT_ID(N'dbo.Reservas', N'U') IS NOT NULL
                        DROP TABLE [Reservas];
                    DROP TABLE [Mesas];
                END

                IF OBJECT_ID(N'dbo.Mesas', N'U') IS NULL
                BEGIN
                    CREATE TABLE [Mesas] (
                        [Id] INT NOT NULL IDENTITY(1,1),
                        [Numero] INT NOT NULL,
                        [Capacidad] INT NOT NULL,
                        [Ubicacion] NVARCHAR(100) NULL,
                        [AmbienteId] INT NOT NULL,
                        CONSTRAINT [PK_Mesas] PRIMARY KEY ([Id]),
                        CONSTRAINT [CK_Mesas_Capacidad] CHECK ([Capacidad] > 0),
                        CONSTRAINT [FK_Mesas_Ambientes] FOREIGN KEY ([AmbienteId]) REFERENCES [Ambientes]([Id]) ON DELETE NO ACTION
                    );
                    CREATE UNIQUE INDEX [IX_Mesas_Numero] ON [Mesas]([Numero]);
                    CREATE INDEX [IX_Mesas_AmbienteId] ON [Mesas]([AmbienteId]);
                END

                IF OBJECT_ID(N'dbo.Reservas', N'U') IS NULL
                BEGIN
                    CREATE TABLE [Reservas] (
                        [Id] INT NOT NULL IDENTITY(1,1),
                        [ClienteId] INT NOT NULL,
                        [AmbienteId] INT NOT NULL,
                        [Fecha] DATE NOT NULL,
                        [HoraInicio] TIME NOT NULL,
                        [HoraFin] TIME NOT NULL,
                        [Personas] INT NOT NULL,
                        [Estado] NVARCHAR(30) NOT NULL,
                        [PedidoId] INT NULL,
                        [CreadoPorUsuarioId] INT NOT NULL,
                        [FechaCreacion] DATETIME2 NOT NULL CONSTRAINT [DF_Reservas_FechaCreacion] DEFAULT (SYSUTCDATETIME()),
                        CONSTRAINT [PK_Reservas] PRIMARY KEY ([Id]),
                        CONSTRAINT [FK_Reservas_Clientes] FOREIGN KEY ([ClienteId]) REFERENCES [Clientes]([Id]) ON DELETE NO ACTION,
                        CONSTRAINT [FK_Reservas_Ambientes] FOREIGN KEY ([AmbienteId]) REFERENCES [Ambientes]([Id]) ON DELETE NO ACTION,
                        CONSTRAINT [FK_Reservas_Pedidos] FOREIGN KEY ([PedidoId]) REFERENCES [Pedidos]([Id]) ON DELETE NO ACTION,
                        CONSTRAINT [FK_Reservas_Usuarios] FOREIGN KEY ([CreadoPorUsuarioId]) REFERENCES [Usuarios]([Id]) ON DELETE NO ACTION,
                        CONSTRAINT [CK_Reservas_HoraFin] CHECK ([HoraFin] > [HoraInicio]),
                        CONSTRAINT [CK_Reservas_Personas] CHECK ([Personas] > 0 AND [Personas] <= 100)
                    );
                    CREATE INDEX [IX_Reservas_AmbienteId_Fecha] ON [Reservas]([AmbienteId], [Fecha]);
                    CREATE INDEX [IX_Reservas_ClienteId] ON [Reservas]([ClienteId]);
                    CREATE INDEX [IX_Reservas_PedidoId] ON [Reservas]([PedidoId]);
                END
                """);

            // Mesas.AmbienteId. Orden: columna → backfill Ambiente 1 → NOT NULL → FK → índice.
            // No borra mesas aunque la suma de capacidades de Ambiente 1 supere 100.
            await db.Database.ExecuteSqlRawAsync("""
                IF OBJECT_ID(N'dbo.Mesas', N'U') IS NOT NULL
                   AND COL_LENGTH(N'dbo.Mesas', N'AmbienteId') IS NULL
                    ALTER TABLE [dbo].[Mesas] ADD [AmbienteId] INT NULL;

                IF OBJECT_ID(N'dbo.Mesas', N'U') IS NOT NULL
                   AND OBJECT_ID(N'dbo.Ambientes', N'U') IS NOT NULL
                   AND COL_LENGTH(N'dbo.Mesas', N'AmbienteId') IS NOT NULL
                    EXEC(N'
                        UPDATE m
                        SET m.[AmbienteId] = a.[Id]
                        FROM [dbo].[Mesas] m
                        INNER JOIN [dbo].[Ambientes] a ON a.[Nombre] = N''Ambiente 1''
                        WHERE m.[AmbienteId] IS NULL;
                    ');

                IF OBJECT_ID(N'dbo.Mesas', N'U') IS NOT NULL
                   AND COL_LENGTH(N'dbo.Mesas', N'AmbienteId') IS NOT NULL
                    EXEC(N'
                        IF EXISTS (
                            SELECT 1 FROM sys.columns
                            WHERE object_id = OBJECT_ID(N''dbo.Mesas'')
                              AND name = N''AmbienteId''
                              AND is_nullable = 1)
                           AND NOT EXISTS (
                                SELECT 1 FROM [dbo].[Mesas] WHERE [AmbienteId] IS NULL)
                            ALTER TABLE [dbo].[Mesas] ALTER COLUMN [AmbienteId] INT NOT NULL;
                    ');

                IF OBJECT_ID(N'dbo.Mesas', N'U') IS NOT NULL
                   AND OBJECT_ID(N'dbo.Ambientes', N'U') IS NOT NULL
                   AND COL_LENGTH(N'dbo.Mesas', N'AmbienteId') IS NOT NULL
                   AND OBJECT_ID(N'dbo.FK_Mesas_Ambientes', N'F') IS NULL
                    EXEC(N'
                        ALTER TABLE [dbo].[Mesas] WITH CHECK
                        ADD CONSTRAINT [FK_Mesas_Ambientes]
                            FOREIGN KEY ([AmbienteId]) REFERENCES [dbo].[Ambientes]([Id]) ON DELETE NO ACTION;
                    ');

                IF OBJECT_ID(N'dbo.Mesas', N'U') IS NOT NULL
                   AND COL_LENGTH(N'dbo.Mesas', N'AmbienteId') IS NOT NULL
                   AND NOT EXISTS (
                        SELECT 1 FROM sys.indexes
                        WHERE name = N'IX_Mesas_AmbienteId'
                          AND object_id = OBJECT_ID(N'dbo.Mesas'))
                    EXEC(N'
                        CREATE INDEX [IX_Mesas_AmbienteId] ON [dbo].[Mesas]([AmbienteId]);
                    ');
                """);

            // Eventos. Sin ReservaId. Sin DELETE físico de Eventos. Sin EventoMesas.
            await db.Database.ExecuteSqlRawAsync("""
                IF OBJECT_ID(N'dbo.Eventos', N'U') IS NULL
                   AND OBJECT_ID(N'dbo.Clientes', N'U') IS NOT NULL
                   AND OBJECT_ID(N'dbo.Ambientes', N'U') IS NOT NULL
                   AND OBJECT_ID(N'dbo.Usuarios', N'U') IS NOT NULL
                BEGIN
                    CREATE TABLE [Eventos] (
                        [Id] INT NOT NULL IDENTITY(1,1),
                        [ClienteId] INT NOT NULL,
                        [AmbienteId] INT NOT NULL,
                        [Fecha] DATE NOT NULL,
                        [HoraInicio] TIME NOT NULL,
                        [HoraFin] TIME NOT NULL,
                        [Personas] INT NOT NULL,
                        [Estado] NVARCHAR(30) NOT NULL,
                        [CreadoPorUsuarioId] INT NOT NULL,
                        [FechaCreacion] DATETIME2 NOT NULL CONSTRAINT [DF_Eventos_FechaCreacion] DEFAULT (SYSUTCDATETIME()),
                        CONSTRAINT [PK_Eventos] PRIMARY KEY ([Id]),
                        CONSTRAINT [FK_Eventos_Clientes] FOREIGN KEY ([ClienteId]) REFERENCES [Clientes]([Id]) ON DELETE NO ACTION,
                        CONSTRAINT [FK_Eventos_Ambientes] FOREIGN KEY ([AmbienteId]) REFERENCES [Ambientes]([Id]) ON DELETE NO ACTION,
                        CONSTRAINT [FK_Eventos_Usuarios] FOREIGN KEY ([CreadoPorUsuarioId]) REFERENCES [Usuarios]([Id]) ON DELETE NO ACTION,
                        CONSTRAINT [CK_Eventos_HoraFin] CHECK ([HoraFin] > [HoraInicio]),
                        CONSTRAINT [CK_Eventos_Personas] CHECK ([Personas] > 0 AND [Personas] <= 100),
                        CONSTRAINT [CK_Eventos_Estado] CHECK ([Estado] IN (N'Confirmada', N'Cancelada', N'Finalizada'))
                    );
                    CREATE INDEX [IX_Eventos_Fecha] ON [Eventos]([Fecha]);
                    CREATE INDEX [IX_Eventos_AmbienteId_Fecha] ON [Eventos]([AmbienteId], [Fecha]);
                    CREATE INDEX [IX_Eventos_ClienteId] ON [Eventos]([ClienteId]);
                END
                """);

            // Reservas.AmbienteId. Orden: ADD NULL → backfill MesaId → backfill ReservaMesas
            // → abortar si queda NULL → NOT NULL + FK + índice → DROP ReservaMesas, EventoMesas y MesaId.
            // No borra filas de Reservas, Eventos, Mesas ni Pedidos. Idempotente.
            await db.Database.ExecuteSqlRawAsync("""
                IF OBJECT_ID(N'dbo.Reservas', N'U') IS NOT NULL
                   AND COL_LENGTH(N'dbo.Reservas', N'AmbienteId') IS NULL
                    ALTER TABLE [dbo].[Reservas] ADD [AmbienteId] INT NULL;

                IF OBJECT_ID(N'dbo.Reservas', N'U') IS NOT NULL
                   AND OBJECT_ID(N'dbo.Mesas', N'U') IS NOT NULL
                   AND COL_LENGTH(N'dbo.Reservas', N'AmbienteId') IS NOT NULL
                   AND COL_LENGTH(N'dbo.Reservas', N'MesaId') IS NOT NULL
                   AND COL_LENGTH(N'dbo.Mesas', N'AmbienteId') IS NOT NULL
                    EXEC(N'
                        UPDATE r
                        SET r.[AmbienteId] = m.[AmbienteId]
                        FROM [dbo].[Reservas] r
                        INNER JOIN [dbo].[Mesas] m ON m.[Id] = r.[MesaId]
                        WHERE r.[AmbienteId] IS NULL
                          AND m.[AmbienteId] IS NOT NULL;
                    ');

                IF OBJECT_ID(N'dbo.Reservas', N'U') IS NOT NULL
                   AND OBJECT_ID(N'dbo.ReservaMesas', N'U') IS NOT NULL
                   AND OBJECT_ID(N'dbo.Mesas', N'U') IS NOT NULL
                   AND COL_LENGTH(N'dbo.Reservas', N'AmbienteId') IS NOT NULL
                   AND COL_LENGTH(N'dbo.Mesas', N'AmbienteId') IS NOT NULL
                    EXEC(N'
                        UPDATE r
                        SET r.[AmbienteId] = x.[AmbienteId]
                        FROM [dbo].[Reservas] r
                        INNER JOIN (
                            SELECT rm.[ReservaId], MIN(m.[AmbienteId]) AS [AmbienteId]
                            FROM [dbo].[ReservaMesas] rm
                            INNER JOIN [dbo].[Mesas] m ON m.[Id] = rm.[MesaId]
                            WHERE m.[AmbienteId] IS NOT NULL
                            GROUP BY rm.[ReservaId]
                        ) x ON x.[ReservaId] = r.[Id]
                        WHERE r.[AmbienteId] IS NULL;
                    ');

                IF OBJECT_ID(N'dbo.Reservas', N'U') IS NOT NULL
                   AND COL_LENGTH(N'dbo.Reservas', N'AmbienteId') IS NOT NULL
                    EXEC(N'
                        IF EXISTS (SELECT 1 FROM [dbo].[Reservas] WHERE [AmbienteId] IS NULL)
                            THROW 50001, N''Reservas.AmbienteId quedó NULL; no se dropean MesaId ni tablas puente.'', 1;
                    ');

                IF OBJECT_ID(N'dbo.Reservas', N'U') IS NOT NULL
                   AND COL_LENGTH(N'dbo.Reservas', N'AmbienteId') IS NOT NULL
                    EXEC(N'
                        IF EXISTS (
                            SELECT 1 FROM sys.columns
                            WHERE object_id = OBJECT_ID(N''dbo.Reservas'')
                              AND name = N''AmbienteId''
                              AND is_nullable = 1)
                           AND NOT EXISTS (
                                SELECT 1 FROM [dbo].[Reservas] WHERE [AmbienteId] IS NULL)
                            ALTER TABLE [dbo].[Reservas] ALTER COLUMN [AmbienteId] INT NOT NULL;
                    ');

                IF OBJECT_ID(N'dbo.Reservas', N'U') IS NOT NULL
                   AND OBJECT_ID(N'dbo.Ambientes', N'U') IS NOT NULL
                   AND COL_LENGTH(N'dbo.Reservas', N'AmbienteId') IS NOT NULL
                   AND OBJECT_ID(N'dbo.FK_Reservas_Ambientes', N'F') IS NULL
                    EXEC(N'
                        ALTER TABLE [dbo].[Reservas] WITH CHECK
                        ADD CONSTRAINT [FK_Reservas_Ambientes]
                            FOREIGN KEY ([AmbienteId]) REFERENCES [dbo].[Ambientes]([Id]) ON DELETE NO ACTION;
                    ');

                IF OBJECT_ID(N'dbo.Reservas', N'U') IS NOT NULL
                   AND COL_LENGTH(N'dbo.Reservas', N'AmbienteId') IS NOT NULL
                   AND NOT EXISTS (
                        SELECT 1 FROM sys.indexes
                        WHERE name = N'IX_Reservas_AmbienteId_Fecha'
                          AND object_id = OBJECT_ID(N'dbo.Reservas'))
                    EXEC(N'
                        CREATE INDEX [IX_Reservas_AmbienteId_Fecha]
                            ON [dbo].[Reservas]([AmbienteId], [Fecha]);
                    ');

                IF OBJECT_ID(N'dbo.Reservas', N'U') IS NOT NULL
                   AND EXISTS (
                        SELECT 1 FROM sys.check_constraints
                        WHERE name = N'CK_Reservas_Personas'
                          AND parent_object_id = OBJECT_ID(N'dbo.Reservas')
                          AND definition NOT LIKE N'%100%')
                    ALTER TABLE [dbo].[Reservas] DROP CONSTRAINT [CK_Reservas_Personas];

                IF OBJECT_ID(N'dbo.Reservas', N'U') IS NOT NULL
                   AND NOT EXISTS (
                        SELECT 1 FROM sys.check_constraints
                        WHERE name = N'CK_Reservas_Personas'
                          AND parent_object_id = OBJECT_ID(N'dbo.Reservas'))
                    ALTER TABLE [dbo].[Reservas] ADD CONSTRAINT [CK_Reservas_Personas]
                        CHECK ([Personas] > 0 AND [Personas] <= 100);

                IF OBJECT_ID(N'dbo.Reservas', N'U') IS NOT NULL
                   AND COL_LENGTH(N'dbo.Reservas', N'AmbienteId') IS NOT NULL
                   AND NOT EXISTS (
                        SELECT 1 FROM sys.columns
                        WHERE object_id = OBJECT_ID(N'dbo.Reservas')
                          AND name = N'AmbienteId'
                          AND is_nullable = 1)
                   AND OBJECT_ID(N'dbo.FK_Reservas_Ambientes', N'F') IS NOT NULL
                   AND EXISTS (
                        SELECT 1 FROM sys.indexes
                        WHERE name = N'IX_Reservas_AmbienteId_Fecha'
                          AND object_id = OBJECT_ID(N'dbo.Reservas'))
                BEGIN
                    IF OBJECT_ID(N'dbo.ReservaMesas', N'U') IS NOT NULL
                        DROP TABLE [dbo].[ReservaMesas];

                    IF OBJECT_ID(N'dbo.EventoMesas', N'U') IS NOT NULL
                        DROP TABLE [dbo].[EventoMesas];

                    IF COL_LENGTH(N'dbo.Reservas', N'MesaId') IS NOT NULL
                    BEGIN
                        IF EXISTS (
                            SELECT 1 FROM sys.indexes
                            WHERE name = N'IX_Reservas_MesaId_Fecha'
                              AND object_id = OBJECT_ID(N'dbo.Reservas'))
                            DROP INDEX [IX_Reservas_MesaId_Fecha] ON [dbo].[Reservas];

                        IF OBJECT_ID(N'dbo.FK_Reservas_Mesas', N'F') IS NOT NULL
                            ALTER TABLE [dbo].[Reservas] DROP CONSTRAINT [FK_Reservas_Mesas];

                        DECLARE @dfMesaId sysname;
                        SELECT @dfMesaId = dc.[name]
                        FROM sys.default_constraints dc
                        INNER JOIN sys.columns c
                            ON c.[default_object_id] = dc.[object_id]
                        WHERE dc.[parent_object_id] = OBJECT_ID(N'dbo.Reservas')
                          AND c.[name] = N'MesaId';
                        IF @dfMesaId IS NOT NULL
                            EXEC(N'ALTER TABLE [dbo].[Reservas] DROP CONSTRAINT [' + @dfMesaId + N']');

                        ALTER TABLE [dbo].[Reservas] DROP COLUMN [MesaId];
                    END
                END
                """);

            // Reservas.PedidoId — cupo liberado al vincular pedido Cobrado (RN-06).
            await db.Database.ExecuteSqlRawAsync("""
                IF OBJECT_ID(N'dbo.Reservas', N'U') IS NOT NULL
                   AND COL_LENGTH(N'dbo.Reservas', N'PedidoId') IS NULL
                    ALTER TABLE [dbo].[Reservas] ADD [PedidoId] INT NULL;

                IF OBJECT_ID(N'dbo.Reservas', N'U') IS NOT NULL
                   AND OBJECT_ID(N'dbo.Pedidos', N'U') IS NOT NULL
                   AND COL_LENGTH(N'dbo.Reservas', N'PedidoId') IS NOT NULL
                   AND OBJECT_ID(N'dbo.FK_Reservas_Pedidos', N'F') IS NULL
                    ALTER TABLE [dbo].[Reservas] WITH CHECK
                        ADD CONSTRAINT [FK_Reservas_Pedidos]
                            FOREIGN KEY ([PedidoId]) REFERENCES [dbo].[Pedidos]([Id]) ON DELETE NO ACTION;

                IF OBJECT_ID(N'dbo.Reservas', N'U') IS NOT NULL
                   AND COL_LENGTH(N'dbo.Reservas', N'PedidoId') IS NOT NULL
                   AND NOT EXISTS (
                        SELECT 1 FROM sys.indexes
                        WHERE name = N'IX_Reservas_PedidoId'
                          AND object_id = OBJECT_ID(N'dbo.Reservas'))
                    CREATE INDEX [IX_Reservas_PedidoId] ON [dbo].[Reservas]([PedidoId]);
                """);

            // Pedidos.MesaId. Orden: columna → FK → índice filtrado → CHECK.
            // Local legado puede quedar NULL. Sin UNIQUE de mesa. Sin backfill. Idempotente.
            await db.Database.ExecuteSqlRawAsync("""
                IF OBJECT_ID(N'dbo.Pedidos', N'U') IS NOT NULL
                   AND COL_LENGTH(N'dbo.Pedidos', N'MesaId') IS NULL
                    ALTER TABLE [dbo].[Pedidos] ADD [MesaId] INT NULL;

                IF OBJECT_ID(N'dbo.Pedidos', N'U') IS NOT NULL
                   AND OBJECT_ID(N'dbo.Mesas', N'U') IS NOT NULL
                   AND COL_LENGTH(N'dbo.Pedidos', N'MesaId') IS NOT NULL
                   AND OBJECT_ID(N'dbo.FK_Pedidos_Mesas', N'F') IS NULL
                    EXEC(N'
                        ALTER TABLE [dbo].[Pedidos] WITH CHECK
                        ADD CONSTRAINT [FK_Pedidos_Mesas]
                            FOREIGN KEY ([MesaId]) REFERENCES [dbo].[Mesas]([Id]) ON DELETE NO ACTION;
                    ');

                IF OBJECT_ID(N'dbo.Pedidos', N'U') IS NOT NULL
                   AND COL_LENGTH(N'dbo.Pedidos', N'MesaId') IS NOT NULL
                   AND NOT EXISTS (
                        SELECT 1 FROM sys.indexes
                        WHERE name = N'IX_Pedidos_MesaId'
                          AND object_id = OBJECT_ID(N'dbo.Pedidos'))
                    EXEC(N'
                        CREATE INDEX [IX_Pedidos_MesaId]
                            ON [dbo].[Pedidos]([MesaId])
                            WHERE [MesaId] IS NOT NULL;
                    ');

                IF OBJECT_ID(N'dbo.Pedidos', N'U') IS NOT NULL
                   AND COL_LENGTH(N'dbo.Pedidos', N'MesaId') IS NOT NULL
                   AND NOT EXISTS (
                        SELECT 1 FROM sys.check_constraints
                        WHERE name = N'CK_Pedidos_MesaPorTipo'
                          AND parent_object_id = OBJECT_ID(N'dbo.Pedidos'))
                    EXEC(N'
                        ALTER TABLE [dbo].[Pedidos] WITH CHECK
                        ADD CONSTRAINT [CK_Pedidos_MesaPorTipo]
                            CHECK (([Tipo] = N''ParaLlevar'' AND [MesaId] IS NULL) OR ([Tipo] = N''Local''));
                    ');
                """);

            // Pedidos.Personas. Orden: columna → CK_Pedidos_Personas → CK_Pedidos_PersonasPorTipo.
            // Local legado puede quedar NULL. ParaLlevar siempre NULL. Sin backfill. Sin índice. Sin FK. Idempotente.
            await db.Database.ExecuteSqlRawAsync("""
                IF OBJECT_ID(N'dbo.Pedidos', N'U') IS NOT NULL
                   AND COL_LENGTH(N'dbo.Pedidos', N'Personas') IS NULL
                    ALTER TABLE [dbo].[Pedidos] ADD [Personas] INT NULL;

                IF OBJECT_ID(N'dbo.Pedidos', N'U') IS NOT NULL
                   AND COL_LENGTH(N'dbo.Pedidos', N'Personas') IS NOT NULL
                   AND NOT EXISTS (
                        SELECT 1 FROM sys.check_constraints
                        WHERE name = N'CK_Pedidos_Personas'
                          AND parent_object_id = OBJECT_ID(N'dbo.Pedidos'))
                    EXEC(N'
                        ALTER TABLE [dbo].[Pedidos] WITH CHECK
                        ADD CONSTRAINT [CK_Pedidos_Personas]
                            CHECK ([Personas] IS NULL OR ([Personas] >= 1 AND [Personas] <= 100));
                    ');

                IF OBJECT_ID(N'dbo.Pedidos', N'U') IS NOT NULL
                   AND COL_LENGTH(N'dbo.Pedidos', N'Personas') IS NOT NULL
                   AND NOT EXISTS (
                        SELECT 1 FROM sys.check_constraints
                        WHERE name = N'CK_Pedidos_PersonasPorTipo'
                          AND parent_object_id = OBJECT_ID(N'dbo.Pedidos'))
                    EXEC(N'
                        ALTER TABLE [dbo].[Pedidos] WITH CHECK
                        ADD CONSTRAINT [CK_Pedidos_PersonasPorTipo]
                            CHECK (([Tipo] = N''ParaLlevar'' AND [Personas] IS NULL) OR ([Tipo] = N''Local''));
                    ');
                """);

            // StockItems / MovimientosStock. Sin semilla. Sin FK a Productos.
            await db.Database.ExecuteSqlRawAsync("""
                IF OBJECT_ID(N'dbo.StockItems', N'U') IS NULL
                BEGIN
                    CREATE TABLE StockItems (
                        Id INT NOT NULL IDENTITY(1,1),
                        Nombre NVARCHAR(100) NOT NULL,
                        Descripcion NVARCHAR(300) NULL,
                        Unidad NVARCHAR(10) NOT NULL,
                        CantidadActual DECIMAL(12,3) NOT NULL CONSTRAINT DF_StockItems_CantidadActual DEFAULT (0),
                        StockMinimo DECIMAL(12,3) NOT NULL CONSTRAINT DF_StockItems_StockMinimo DEFAULT (0),
                        Activo BIT NOT NULL CONSTRAINT DF_StockItems_Activo DEFAULT (1),
                        Version ROWVERSION NOT NULL,
                        CONSTRAINT PK_StockItems PRIMARY KEY (Id),
                        CONSTRAINT CK_StockItems_Unidad CHECK (Unidad IN (N'Unidad', N'Kg', N'g', N'L', N'ml', N'Botella', N'Lata', N'Caja', N'Docena', N'Barril')),
                        CONSTRAINT CK_StockItems_CantidadActual CHECK (CantidadActual >= 0),
                        CONSTRAINT CK_StockItems_StockMinimo CHECK (StockMinimo >= 0)
                    );
                    CREATE UNIQUE INDEX UX_StockItems_Nombre ON StockItems(Nombre);
                    CREATE INDEX IX_StockItems_Activo ON StockItems(Activo);
                END

                IF OBJECT_ID(N'dbo.MovimientosStock', N'U') IS NULL
                BEGIN
                    CREATE TABLE MovimientosStock (
                        Id INT NOT NULL IDENTITY(1,1),
                        StockItemId INT NOT NULL,
                        Tipo NVARCHAR(10) NOT NULL,
                        Cantidad DECIMAL(12,3) NOT NULL,
                        Motivo NVARCHAR(200) NULL,
                        FechaUtc DATETIME2 NOT NULL CONSTRAINT DF_MovimientosStock_FechaUtc DEFAULT (SYSUTCDATETIME()),
                        RegistradoPorUsuarioId INT NOT NULL,
                        CONSTRAINT PK_MovimientosStock PRIMARY KEY (Id),
                        CONSTRAINT FK_MovimientosStock_StockItems FOREIGN KEY (StockItemId) REFERENCES StockItems(Id) ON DELETE NO ACTION,
                        CONSTRAINT FK_MovimientosStock_Usuarios FOREIGN KEY (RegistradoPorUsuarioId) REFERENCES Usuarios(Id) ON DELETE NO ACTION,
                        CONSTRAINT CK_MovimientosStock_Tipo CHECK (Tipo IN (N'Entrada', N'Salida')),
                        CONSTRAINT CK_MovimientosStock_Cantidad CHECK (Cantidad > 0)
                    );
                    CREATE INDEX IX_MovimientosStock_StockItemId_FechaUtc ON MovimientosStock(StockItemId, FechaUtc DESC);
                END

                IF OBJECT_ID(N'dbo.StockItems', N'U') IS NOT NULL
                   AND (
                        NOT EXISTS (
                            SELECT 1 FROM sys.check_constraints
                            WHERE name = N'CK_StockItems_Unidad'
                              AND parent_object_id = OBJECT_ID(N'dbo.StockItems'))
                        OR EXISTS (
                            SELECT 1 FROM sys.check_constraints
                            WHERE name = N'CK_StockItems_Unidad'
                              AND parent_object_id = OBJECT_ID(N'dbo.StockItems')
                              AND definition NOT LIKE N'%Botella%')
                   )
                BEGIN
                    IF EXISTS (
                        SELECT 1 FROM sys.check_constraints
                        WHERE name = N'CK_StockItems_Unidad'
                          AND parent_object_id = OBJECT_ID(N'dbo.StockItems'))
                        ALTER TABLE StockItems DROP CONSTRAINT CK_StockItems_Unidad;

                    ALTER TABLE StockItems WITH CHECK
                        ADD CONSTRAINT CK_StockItems_Unidad
                        CHECK (Unidad IN (N'Unidad', N'Kg', N'g', N'L', N'ml', N'Botella', N'Lata', N'Caja', N'Docena', N'Barril'));
                END
                """);

            // Proveedores antes de la FK. Sin semilla. ALTER idempotente si MovimientosStock o StockItems ya existen.
            await db.Database.ExecuteSqlRawAsync("""
                IF OBJECT_ID(N'dbo.Proveedores', N'U') IS NULL
                BEGIN
                    CREATE TABLE Proveedores (
                        Id INT NOT NULL IDENTITY(1,1),
                        Nombre NVARCHAR(100) NOT NULL,
                        Contacto NVARCHAR(100) NULL,
                        Telefono NVARCHAR(30) NULL,
                        Email NVARCHAR(150) NULL,
                        Notas NVARCHAR(300) NULL,
                        Activo BIT NOT NULL CONSTRAINT DF_Proveedores_Activo DEFAULT (1),
                        CONSTRAINT PK_Proveedores PRIMARY KEY (Id)
                    );
                    CREATE UNIQUE INDEX UX_Proveedores_Nombre ON Proveedores(Nombre);
                    CREATE INDEX IX_Proveedores_Activo ON Proveedores(Activo);
                END

                IF OBJECT_ID(N'dbo.MovimientosStock', N'U') IS NOT NULL
                   AND COL_LENGTH(N'dbo.MovimientosStock', N'ProveedorId') IS NULL
                    ALTER TABLE MovimientosStock ADD ProveedorId INT NULL;

                IF OBJECT_ID(N'dbo.MovimientosStock', N'U') IS NOT NULL
                   AND OBJECT_ID(N'dbo.Proveedores', N'U') IS NOT NULL
                   AND COL_LENGTH(N'dbo.MovimientosStock', N'ProveedorId') IS NOT NULL
                   AND NOT EXISTS (
                        SELECT 1 FROM sys.foreign_keys
                        WHERE name = N'FK_MovimientosStock_Proveedores')
                    EXEC(N'
                        ALTER TABLE MovimientosStock ADD CONSTRAINT FK_MovimientosStock_Proveedores
                            FOREIGN KEY (ProveedorId) REFERENCES Proveedores(Id) ON DELETE NO ACTION;
                    ');

                IF OBJECT_ID(N'dbo.MovimientosStock', N'U') IS NOT NULL
                   AND COL_LENGTH(N'dbo.MovimientosStock', N'ProveedorId') IS NOT NULL
                   AND NOT EXISTS (
                        SELECT 1 FROM sys.check_constraints
                        WHERE name = N'CK_MovimientosStock_ProveedorSoloEntrada'
                          AND parent_object_id = OBJECT_ID(N'dbo.MovimientosStock'))
                    EXEC(N'
                        ALTER TABLE MovimientosStock ADD CONSTRAINT CK_MovimientosStock_ProveedorSoloEntrada
                            CHECK (ProveedorId IS NULL OR Tipo = N''Entrada'');
                    ');

                IF OBJECT_ID(N'dbo.MovimientosStock', N'U') IS NOT NULL
                   AND COL_LENGTH(N'dbo.MovimientosStock', N'ProveedorId') IS NOT NULL
                   AND NOT EXISTS (
                        SELECT 1 FROM sys.indexes
                        WHERE name = N'IX_MovimientosStock_ProveedorId'
                          AND object_id = OBJECT_ID(N'dbo.MovimientosStock'))
                    EXEC(N'
                        CREATE INDEX IX_MovimientosStock_ProveedorId
                            ON MovimientosStock(ProveedorId)
                            WHERE ProveedorId IS NOT NULL;
                    ');

                IF OBJECT_ID(N'dbo.StockItems', N'U') IS NOT NULL
                   AND COL_LENGTH(N'dbo.StockItems', N'ProveedorId') IS NULL
                    ALTER TABLE StockItems ADD ProveedorId INT NULL;

                IF OBJECT_ID(N'dbo.StockItems', N'U') IS NOT NULL
                   AND OBJECT_ID(N'dbo.Proveedores', N'U') IS NOT NULL
                   AND COL_LENGTH(N'dbo.StockItems', N'ProveedorId') IS NOT NULL
                   AND NOT EXISTS (
                        SELECT 1 FROM sys.foreign_keys
                        WHERE name = N'FK_StockItems_Proveedores')
                    EXEC(N'
                        ALTER TABLE StockItems ADD CONSTRAINT FK_StockItems_Proveedores
                            FOREIGN KEY (ProveedorId) REFERENCES Proveedores(Id) ON DELETE NO ACTION;
                    ');

                IF OBJECT_ID(N'dbo.StockItems', N'U') IS NOT NULL
                   AND COL_LENGTH(N'dbo.StockItems', N'ProveedorId') IS NOT NULL
                   AND NOT EXISTS (
                        SELECT 1 FROM sys.indexes
                        WHERE name = N'IX_StockItems_ProveedorId'
                          AND object_id = OBJECT_ID(N'dbo.StockItems'))
                    EXEC(N'
                        CREATE INDEX IX_StockItems_ProveedorId
                            ON StockItems(ProveedorId)
                            WHERE ProveedorId IS NOT NULL;
                    ');
                """);

            // Opción de alta para minorista o compra ocasional. No asigna ítems existentes.
            await db.Database.ExecuteSqlRawAsync("""
                IF OBJECT_ID(N'dbo.Proveedores', N'U') IS NOT NULL
                   AND NOT EXISTS (SELECT 1 FROM dbo.Proveedores WHERE Nombre = N'Otro')
                    INSERT INTO dbo.Proveedores (Nombre, Activo) VALUES (N'Otro', 1);
                """);

            // PrecioCompra. ALTER idempotente si StockItems o MovimientosStock ya existen.
            // Sin DEFAULT distinto de NULL. Sin índice extra. Sin UPDATE de precios. Sin backfill.
            await db.Database.ExecuteSqlRawAsync("""
                IF OBJECT_ID(N'dbo.StockItems', N'U') IS NOT NULL
                   AND COL_LENGTH(N'dbo.StockItems', N'PrecioCompra') IS NULL
                    ALTER TABLE StockItems ADD PrecioCompra DECIMAL(10,2) NULL;

                IF OBJECT_ID(N'dbo.StockItems', N'U') IS NOT NULL
                   AND COL_LENGTH(N'dbo.StockItems', N'PrecioCompra') IS NOT NULL
                   AND NOT EXISTS (
                        SELECT 1 FROM sys.check_constraints
                        WHERE name = N'CK_StockItems_PrecioCompra'
                          AND parent_object_id = OBJECT_ID(N'dbo.StockItems'))
                    EXEC(N'
                        ALTER TABLE StockItems ADD CONSTRAINT CK_StockItems_PrecioCompra
                            CHECK (PrecioCompra IS NULL OR PrecioCompra > 0);
                    ');

                IF OBJECT_ID(N'dbo.MovimientosStock', N'U') IS NOT NULL
                   AND COL_LENGTH(N'dbo.MovimientosStock', N'PrecioCompra') IS NULL
                    ALTER TABLE MovimientosStock ADD PrecioCompra DECIMAL(10,2) NULL;

                IF OBJECT_ID(N'dbo.MovimientosStock', N'U') IS NOT NULL
                   AND COL_LENGTH(N'dbo.MovimientosStock', N'PrecioCompra') IS NOT NULL
                   AND NOT EXISTS (
                        SELECT 1 FROM sys.check_constraints
                        WHERE name = N'CK_MovimientosStock_PrecioCompra'
                          AND parent_object_id = OBJECT_ID(N'dbo.MovimientosStock'))
                    EXEC(N'
                        ALTER TABLE MovimientosStock ADD CONSTRAINT CK_MovimientosStock_PrecioCompra
                            CHECK (PrecioCompra IS NULL OR PrecioCompra > 0);
                    ');

                IF OBJECT_ID(N'dbo.MovimientosStock', N'U') IS NOT NULL
                   AND COL_LENGTH(N'dbo.MovimientosStock', N'PrecioCompra') IS NOT NULL
                   AND NOT EXISTS (
                        SELECT 1 FROM sys.check_constraints
                        WHERE name = N'CK_MovimientosStock_PrecioSoloEntrada'
                          AND parent_object_id = OBJECT_ID(N'dbo.MovimientosStock'))
                    EXEC(N'
                        ALTER TABLE MovimientosStock ADD CONSTRAINT CK_MovimientosStock_PrecioSoloEntrada
                            CHECK (PrecioCompra IS NULL OR Tipo = N''Entrada'');
                    ');
                """);

            // Notificaciones. Sin semilla. No altera StockItems ni MovimientosStock.
            await db.Database.ExecuteSqlRawAsync("""
                IF OBJECT_ID(N'dbo.Notificaciones', N'U') IS NULL
                   AND OBJECT_ID(N'dbo.Usuarios', N'U') IS NOT NULL
                   AND OBJECT_ID(N'dbo.StockItems', N'U') IS NOT NULL
                   AND OBJECT_ID(N'dbo.MovimientosStock', N'U') IS NOT NULL
                BEGIN
                    CREATE TABLE Notificaciones (
                        Id INT NOT NULL IDENTITY(1,1),
                        UsuarioId INT NOT NULL,
                        Titulo NVARCHAR(120) NOT NULL,
                        Mensaje NVARCHAR(500) NOT NULL,
                        Tipo NVARCHAR(20) NOT NULL,
                        Leida BIT NOT NULL CONSTRAINT DF_Notificaciones_Leida DEFAULT (0),
                        LeidaUtc DATETIME2 NULL,
                        FechaUtc DATETIME2 NOT NULL CONSTRAINT DF_Notificaciones_FechaUtc DEFAULT (SYSUTCDATETIME()),
                        StockItemId INT NOT NULL,
                        MovimientoStockId INT NOT NULL,
                        CONSTRAINT PK_Notificaciones PRIMARY KEY (Id),
                        CONSTRAINT FK_Notificaciones_Usuarios FOREIGN KEY (UsuarioId) REFERENCES Usuarios(Id) ON DELETE NO ACTION,
                        CONSTRAINT FK_Notificaciones_StockItems FOREIGN KEY (StockItemId) REFERENCES StockItems(Id) ON DELETE NO ACTION,
                        CONSTRAINT FK_Notificaciones_MovimientosStock FOREIGN KEY (MovimientoStockId) REFERENCES MovimientosStock(Id) ON DELETE NO ACTION,
                        CONSTRAINT CK_Notificaciones_Tipo CHECK (Tipo IN (N'StockAlerta'))
                    );
                    CREATE INDEX IX_Notificaciones_UsuarioId_FechaUtc ON Notificaciones(UsuarioId, FechaUtc DESC);
                    CREATE INDEX IX_Notificaciones_UsuarioId_NoLeidas ON Notificaciones(UsuarioId) WHERE Leida = 0;
                    CREATE UNIQUE INDEX UX_Notificaciones_Usuario_Movimiento ON Notificaciones(UsuarioId, MovimientoStockId);
                END
                """);

            // Promociones: tipo y comprasCada. Filas previas quedan Comida / 5. No borra filas ni toca Pedidos.
            await db.Database.ExecuteSqlRawAsync("""
                IF OBJECT_ID(N'dbo.Promociones', N'U') IS NULL
                BEGIN
                    CREATE TABLE Promociones (
                        Id INT NOT NULL IDENTITY(1,1),
                        Nombre NVARCHAR(100) NOT NULL,
                        Descripcion NVARCHAR(500) NOT NULL,
                        Tipo NVARCHAR(20) NOT NULL,
                        ComprasCada INT NOT NULL,
                        VigenteDesde DATE NOT NULL,
                        VigenteHasta DATE NOT NULL,
                        Activo BIT NOT NULL CONSTRAINT DF_Promociones_Activo DEFAULT (1),
                        CONSTRAINT PK_Promociones PRIMARY KEY (Id),
                        CONSTRAINT CK_Promociones_Vigencia CHECK (VigenteHasta >= VigenteDesde),
                        CONSTRAINT CK_Promociones_Tipo CHECK (Tipo IN (N'Comida', N'Bebida', N'Picada', N'Comida y bebida')),
                        CONSTRAINT CK_Promociones_ComprasCada CHECK (ComprasCada >= 1)
                    );
                    CREATE INDEX IX_Promociones_Activo_Vigencia ON Promociones(Activo, VigenteDesde, VigenteHasta);
                END

                IF OBJECT_ID(N'dbo.Promociones', N'U') IS NOT NULL AND COL_LENGTH(N'dbo.Promociones', N'Tipo') IS NULL
                    ALTER TABLE dbo.Promociones ADD Tipo NVARCHAR(20) NULL;

                IF OBJECT_ID(N'dbo.Promociones', N'U') IS NOT NULL AND COL_LENGTH(N'dbo.Promociones', N'ComprasCada') IS NULL
                    ALTER TABLE dbo.Promociones ADD ComprasCada INT NULL;
                """);

            await db.Database.ExecuteSqlRawAsync("""
                IF OBJECT_ID(N'dbo.Promociones', N'U') IS NOT NULL
                    EXEC(N'
                        UPDATE dbo.Promociones SET Tipo = N''Comida'' WHERE Tipo IS NULL;
                        UPDATE dbo.Promociones SET ComprasCada = 5 WHERE ComprasCada IS NULL OR ComprasCada < 1;
                    ');

                IF EXISTS (
                    SELECT 1 FROM sys.columns
                    WHERE object_id = OBJECT_ID(N'dbo.Promociones') AND name = N'Tipo' AND is_nullable = 1)
                    EXEC(N'ALTER TABLE dbo.Promociones ALTER COLUMN Tipo NVARCHAR(20) NOT NULL;');

                IF EXISTS (
                    SELECT 1 FROM sys.columns
                    WHERE object_id = OBJECT_ID(N'dbo.Promociones') AND name = N'ComprasCada' AND is_nullable = 1)
                    EXEC(N'ALTER TABLE dbo.Promociones ALTER COLUMN ComprasCada INT NOT NULL;');

                IF OBJECT_ID(N'dbo.Promociones', N'U') IS NOT NULL
                   AND EXISTS (
                        SELECT 1 FROM sys.check_constraints
                        WHERE name = N'CK_Promociones_Tipo'
                          AND parent_object_id = OBJECT_ID(N'dbo.Promociones')
                          AND definition NOT LIKE N'%Comida y bebida%')
                    ALTER TABLE dbo.Promociones DROP CONSTRAINT CK_Promociones_Tipo;

                IF OBJECT_ID(N'dbo.Promociones', N'U') IS NOT NULL
                   AND NOT EXISTS (
                        SELECT 1 FROM sys.check_constraints
                        WHERE name = N'CK_Promociones_Tipo' AND parent_object_id = OBJECT_ID(N'dbo.Promociones'))
                    EXEC(N'
                        ALTER TABLE dbo.Promociones ADD CONSTRAINT CK_Promociones_Tipo
                            CHECK (Tipo IN (N''Comida'', N''Bebida'', N''Picada'', N''Comida y bebida''));
                    ');

                IF OBJECT_ID(N'dbo.Promociones', N'U') IS NOT NULL
                   AND NOT EXISTS (
                        SELECT 1 FROM sys.check_constraints
                        WHERE name = N'CK_Promociones_ComprasCada' AND parent_object_id = OBJECT_ID(N'dbo.Promociones'))
                    EXEC(N'
                        ALTER TABLE dbo.Promociones ADD CONSTRAINT CK_Promociones_ComprasCada
                            CHECK (ComprasCada >= 1);
                    ');

                IF OBJECT_ID(N'dbo.PromocionProductos', N'U') IS NULL
                   AND OBJECT_ID(N'dbo.Promociones', N'U') IS NOT NULL
                   AND OBJECT_ID(N'dbo.Productos', N'U') IS NOT NULL
                BEGIN
                    CREATE TABLE dbo.PromocionProductos (
                        PromocionId INT NOT NULL,
                        ProductoId INT NOT NULL,
                        CONSTRAINT PK_PromocionProductos PRIMARY KEY (PromocionId, ProductoId),
                        CONSTRAINT FK_PromocionProductos_Promociones FOREIGN KEY (PromocionId) REFERENCES dbo.Promociones(Id) ON DELETE NO ACTION,
                        CONSTRAINT FK_PromocionProductos_Productos FOREIGN KEY (ProductoId) REFERENCES dbo.Productos(Id) ON DELETE NO ACTION
                    );
                    CREATE INDEX IX_PromocionProductos_ProductoId ON dbo.PromocionProductos(ProductoId);
                END

                IF OBJECT_ID(N'dbo.PromocionProductos', N'U') IS NOT NULL
                   AND COL_LENGTH(N'dbo.Promociones', N'ProductoId') IS NOT NULL
                    EXEC(N'
                        INSERT INTO dbo.PromocionProductos (PromocionId, ProductoId)
                        SELECT p.Id, p.ProductoId
                        FROM dbo.Promociones p
                        WHERE p.ProductoId IS NOT NULL
                          AND NOT EXISTS (
                                SELECT 1 FROM dbo.PromocionProductos pp
                                WHERE pp.PromocionId = p.Id AND pp.ProductoId = p.ProductoId);
                    ');

                IF OBJECT_ID(N'dbo.Promociones', N'U') IS NOT NULL
                   AND COL_LENGTH(N'dbo.Promociones', N'ProductoId') IS NOT NULL
                    EXEC(N'
                        IF EXISTS (
                            SELECT 1 FROM sys.indexes
                            WHERE name = N''IX_Promociones_ProductoId'' AND object_id = OBJECT_ID(N''dbo.Promociones''))
                            DROP INDEX IX_Promociones_ProductoId ON dbo.Promociones;

                        IF EXISTS (
                            SELECT 1 FROM sys.foreign_keys
                            WHERE name = N''FK_Promociones_Productos'')
                            ALTER TABLE dbo.Promociones DROP CONSTRAINT FK_Promociones_Productos;

                        ALTER TABLE dbo.Promociones DROP COLUMN ProductoId;
                    ');

                IF OBJECT_ID(N'dbo.ClientePromociones', N'U') IS NULL
                   AND OBJECT_ID(N'dbo.Clientes', N'U') IS NOT NULL
                   AND OBJECT_ID(N'dbo.Promociones', N'U') IS NOT NULL
                BEGIN
                    CREATE TABLE dbo.ClientePromociones (
                        Id INT NOT NULL IDENTITY(1,1),
                        ClienteId INT NOT NULL,
                        PromocionId INT NOT NULL,
                        ComprasAlActivar INT NOT NULL,
                        Ciclos INT NOT NULL,
                        ActivadaUtc DATETIME2 NOT NULL CONSTRAINT DF_ClientePromociones_ActivadaUtc DEFAULT (SYSUTCDATETIME()),
                        ActualizadaUtc DATETIME2 NOT NULL CONSTRAINT DF_ClientePromociones_ActualizadaUtc DEFAULT (SYSUTCDATETIME()),
                        CONSTRAINT PK_ClientePromociones PRIMARY KEY (Id),
                        CONSTRAINT FK_ClientePromociones_Clientes FOREIGN KEY (ClienteId) REFERENCES dbo.Clientes(Id) ON DELETE NO ACTION,
                        CONSTRAINT FK_ClientePromociones_Promociones FOREIGN KEY (PromocionId) REFERENCES dbo.Promociones(Id) ON DELETE NO ACTION,
                        CONSTRAINT CK_ClientePromociones_ComprasAlActivar CHECK (ComprasAlActivar >= 1),
                        CONSTRAINT CK_ClientePromociones_Ciclos CHECK (Ciclos >= 1)
                    );
                    CREATE UNIQUE INDEX UX_ClientePromociones_Cliente_Promocion ON dbo.ClientePromociones(ClienteId, PromocionId);
                    CREATE INDEX IX_ClientePromociones_PromocionId ON dbo.ClientePromociones(PromocionId);
                END

                IF OBJECT_ID(N'dbo.Promociones', N'U') IS NOT NULL
                   AND COL_LENGTH(N'dbo.Promociones', N'Alcance') IS NULL
                    ALTER TABLE dbo.Promociones ADD Alcance NVARCHAR(20) NOT NULL
                        CONSTRAINT DF_Promociones_Alcance DEFAULT (N'Cliente');

                IF OBJECT_ID(N'dbo.Promociones', N'U') IS NOT NULL
                   AND NOT EXISTS (
                        SELECT 1 FROM sys.check_constraints
                        WHERE name = N'CK_Promociones_Alcance' AND parent_object_id = OBJECT_ID(N'dbo.Promociones'))
                    EXEC(N'
                        ALTER TABLE dbo.Promociones ADD CONSTRAINT CK_Promociones_Alcance
                            CHECK (Alcance IN (N''Cliente'', N''General''));
                    ');

                IF OBJECT_ID(N'dbo.Pedidos', N'U') IS NOT NULL
                   AND OBJECT_ID(N'dbo.Promociones', N'U') IS NOT NULL
                   AND COL_LENGTH(N'dbo.Pedidos', N'PromocionId') IS NULL
                    ALTER TABLE dbo.Pedidos ADD PromocionId INT NULL;

                EXEC(N'
                    IF OBJECT_ID(N''dbo.Pedidos'', N''U'') IS NOT NULL
                       AND COL_LENGTH(N''dbo.Pedidos'', N''PromocionId'') IS NOT NULL
                       AND NOT EXISTS (
                            SELECT 1 FROM sys.foreign_keys
                            WHERE name = N''FK_Pedidos_Promociones'')
                        ALTER TABLE dbo.Pedidos ADD CONSTRAINT FK_Pedidos_Promociones
                            FOREIGN KEY (PromocionId) REFERENCES dbo.Promociones(Id) ON DELETE NO ACTION;

                    IF OBJECT_ID(N''dbo.Pedidos'', N''U'') IS NOT NULL
                       AND COL_LENGTH(N''dbo.Pedidos'', N''PromocionId'') IS NOT NULL
                       AND NOT EXISTS (
                            SELECT 1 FROM sys.indexes
                            WHERE name = N''IX_Pedidos_PromocionId'' AND object_id = OBJECT_ID(N''dbo.Pedidos''))
                        CREATE INDEX IX_Pedidos_PromocionId ON dbo.Pedidos(PromocionId) WHERE PromocionId IS NOT NULL;
                ');
                """);

            // HistoriaRestaurante. Singleton Id = 1. Sin IDENTITY, sin Activo, sin ROWVERSION, sin índices extra.
            // INSERT solo si no existe Id = 1. En Development, UPDATE suave si sigue placeholder (ver apply-historia-semilla.sql).
            await db.Database.ExecuteSqlRawAsync("""
                IF OBJECT_ID(N'dbo.HistoriaRestaurante', N'U') IS NULL
                   AND OBJECT_ID(N'dbo.Usuarios', N'U') IS NOT NULL
                BEGIN
                    CREATE TABLE dbo.HistoriaRestaurante (
                        Id INT NOT NULL,
                        Titulo NVARCHAR(120) NOT NULL,
                        Texto NVARCHAR(4000) NOT NULL,
                        ActualizadoUtc DATETIME2 NULL,
                        ActualizadoPorUsuarioId INT NULL,
                        CONSTRAINT PK_HistoriaRestaurante PRIMARY KEY (Id),
                        CONSTRAINT CK_HistoriaRestaurante_Singleton CHECK (Id = 1),
                        CONSTRAINT CK_HistoriaRestaurante_Titulo CHECK (LEN(Titulo) BETWEEN 1 AND 120),
                        CONSTRAINT CK_HistoriaRestaurante_Texto CHECK (LEN(Texto) BETWEEN 1 AND 4000),
                        CONSTRAINT FK_HistoriaRestaurante_Usuarios FOREIGN KEY (ActualizadoPorUsuarioId) REFERENCES dbo.Usuarios(Id) ON DELETE NO ACTION
                    );
                END
                """);

            await db.Database.ExecuteSqlInterpolatedAsync($"""
                IF OBJECT_ID(N'dbo.HistoriaRestaurante', N'U') IS NOT NULL
                   AND NOT EXISTS (SELECT 1 FROM dbo.HistoriaRestaurante WHERE Id = 1)
                BEGIN
                    INSERT INTO dbo.HistoriaRestaurante (Id, Titulo, Texto, ActualizadoUtc, ActualizadoPorUsuarioId)
                    VALUES (1, {HistoriaSemillaTitulo}, {HistoriaSemillaTexto}, NULL, NULL);
                END
                """);

            if (env.IsDevelopment())
            {
                // Migración suave local: misma lógica que .cursor/scripts/apply-historia-semilla.sql (no pisa ediciones reales del Admin).
                await db.Database.ExecuteSqlInterpolatedAsync($"""
                    IF OBJECT_ID(N'dbo.HistoriaRestaurante', N'U') IS NOT NULL
                    BEGIN
                        UPDATE dbo.HistoriaRestaurante
                        SET Titulo = {HistoriaSemillaTitulo},
                            Texto = {HistoriaSemillaTexto},
                            ActualizadoUtc = NULL,
                            ActualizadoPorUsuarioId = NULL
                        WHERE Id = 1
                          AND (
                            Texto LIKE N'%administrador puede reemplazar este texto%'
                            OR CHARINDEX(N'[img:/fotos/Logo-Nombre.jpg', Texto) > 0
                            OR CHARINDEX(N'[img:/fotos/fondo-madera-luces.jpg', Texto) > 0
                            OR LEN(Texto) < 200
                            OR Titulo LIKE N'%Ã%'
                            OR Titulo LIKE N'%â€%'
                            OR Texto LIKE N'%Ã%'
                            OR Texto LIKE N'%â€%'
                            OR Texto LIKE N'%naciÃ³%'
                          );
                    END
                    """);
            }
        }

        var ambientesCatalogo = new[] { "Ambiente 1", "Ambiente 2" };
        var ambientesExistentes = await db.Ambientes.Select(a => a.Nombre).ToListAsync();
        var ambientesFaltantes = ambientesCatalogo
            .Where(nombre => !ambientesExistentes.Contains(nombre, StringComparer.OrdinalIgnoreCase))
            .Select(nombre => new Ambiente { Nombre = nombre, CapacidadMaxima = 100 })
            .ToList();
        if (ambientesFaltantes.Count > 0)
        {
            db.Ambientes.AddRange(ambientesFaltantes);
            await db.SaveChangesAsync();
            logger.LogInformation("Ambientes seed aplicados (Ambiente 1 y Ambiente 2, CapacidadMaxima 100)");
        }

        var ambiente1 = await db.Ambientes.FirstAsync(a => a.Nombre == "Ambiente 1");
        var mesasSinAmbiente = await db.Mesas.Where(m => m.AmbienteId == 0).ToListAsync();
        if (mesasSinAmbiente.Count > 0)
        {
            foreach (var mesa in mesasSinAmbiente)
                mesa.AmbienteId = ambiente1.Id;
            await db.SaveChangesAsync();
        }

        var sumaCapacidadAmbiente1 = await db.Mesas
            .Where(m => m.AmbienteId == ambiente1.Id)
            .SumAsync(m => (int?)m.Capacidad) ?? 0;
        if (sumaCapacidadAmbiente1 > ambiente1.CapacidadMaxima)
        {
            logger.LogWarning(
                "Ambiente 1: suma de capacidades de mesas {Suma} supera CapacidadMaxima {Max}. No se borran mesas.",
                sumaCapacidadAmbiente1,
                ambiente1.CapacidadMaxima);
        }

        if (!await db.Mesas.AnyAsync())
        {
            db.Mesas.AddRange(
                new Mesa { Numero = 1, Capacidad = 2, AmbienteId = ambiente1.Id },
                new Mesa { Numero = 2, Capacidad = 4, AmbienteId = ambiente1.Id },
                new Mesa { Numero = 3, Capacidad = 4, AmbienteId = ambiente1.Id },
                new Mesa { Numero = 4, Capacidad = 6, AmbienteId = ambiente1.Id });
            await db.SaveChangesAsync();
            logger.LogInformation("Mesas seed aplicadas (numeros 1-4, capacidades 2, 4, 4, 6, Ambiente 1)");
        }

        var puestosCatalogo = new[]
        {
            "Mozo", "Moza", "Cocinero", "Cajera", "Cocinera",
            "Bachero", "Encargado", "Pastelera", "Ayudante de cocina"
        };
        var puestosExistentes = await db.Puestos.Select(p => p.Nombre).ToListAsync();
        var puestosFaltantes = puestosCatalogo
            .Where(nombre => !puestosExistentes.Contains(nombre, StringComparer.OrdinalIgnoreCase))
            .Select(nombre => new Puesto { Nombre = nombre })
            .ToList();
        if (puestosFaltantes.Count > 0)
        {
            db.Puestos.AddRange(puestosFaltantes);
            await db.SaveChangesAsync();
            logger.LogInformation("Puestos seed aplicados (catálogo fijo, idempotente por Nombre)");
        }

        if (!await db.Roles.AnyAsync())
        {
            db.Roles.AddRange(
                new Rol { Nombre = RolesSistema.Admin, Descripcion = "Administrador del sistema" },
                new Rol { Nombre = RolesSistema.Empleado, Descripcion = "Empleado del restaurante" },
                new Rol { Nombre = RolesSistema.Cliente, Descripcion = "Cliente" });
            await db.SaveChangesAsync();
            logger.LogInformation("Roles seed aplicados: Admin, Empleado, Cliente");
        }

        if (!await db.Permisos.AnyAsync())
        {
            db.Permisos.AddRange(
                new Permiso { Codigo = "auth.login", Nombre = "Iniciar sesión" },
                new Permiso { Codigo = "menu.manage", Nombre = "Gestionar menú" },
                new Permiso { Codigo = "pedidos.manage", Nombre = "Gestionar pedidos" });
            await db.SaveChangesAsync();

            var admin = await db.Roles.FirstAsync(r => r.Nombre == RolesSistema.Admin);
            var permisos = await db.Permisos.ToListAsync();
            foreach (var permiso in permisos)
            {
                db.RolPermisos.Add(new RolPermiso { RolId = admin.Id, PermisoId = permiso.Id });
            }

            await db.SaveChangesAsync();
            logger.LogInformation("Permisos seed aplicados");
        }

        var adminEmail = (config["Seed:AdminEmail"] ?? DevAdminEmail).Trim().ToLowerInvariant();
        var adminPassword = config["Seed:AdminPassword"] ?? DevAdminPassword;

        if (env.IsDevelopment() && !await db.Usuarios.AnyAsync(u => u.Email == adminEmail))
        {
            var adminRol = await db.Roles.FirstAsync(r => r.Nombre == RolesSistema.Admin);
            db.Usuarios.Add(new Usuario
            {
                Nombre = "Administrador Dev",
                Email = adminEmail,
                PasswordHash = hasher.Hash(adminPassword),
                AuthProvider = AuthProvider.Local,
                RolId = adminRol.Id,
                Estado = UsuarioEstado.Activo
            });
            await db.SaveChangesAsync();
            logger.LogInformation(
                "Usuario Admin Development creado: {Email} / password documentado en appsettings.Development.json",
                adminEmail);
        }

        if (env.IsDevelopment() && !await db.Usuarios.AnyAsync(u => u.Email == DevEmpleadoEmail))
        {
            var empleadoRol = await db.Roles.FirstAsync(r => r.Nombre == RolesSistema.Empleado);
            db.Usuarios.Add(new Usuario
            {
                Nombre = "Empleado Dev",
                Email = DevEmpleadoEmail,
                PasswordHash = hasher.Hash(DevEmpleadoPassword),
                AuthProvider = AuthProvider.Local,
                RolId = empleadoRol.Id,
                Estado = UsuarioEstado.Activo
            });
            await db.SaveChangesAsync();
            logger.LogInformation(
                "Usuario Empleado Development creado: {Email} (para validar RN-03)",
                DevEmpleadoEmail);
        }

        if (env.IsDevelopment() && !await db.Usuarios.AnyAsync(u => u.Email == DevClienteEmail))
        {
            var clienteRol = await db.Roles.FirstAsync(r => r.Nombre == RolesSistema.Cliente);
            db.Usuarios.Add(new Usuario
            {
                Nombre = "Cliente Dev",
                Email = DevClienteEmail,
                PasswordHash = hasher.Hash(DevClientePassword),
                AuthProvider = AuthProvider.Local,
                RolId = clienteRol.Id,
                Estado = UsuarioEstado.Activo
            });
            await db.SaveChangesAsync();
            logger.LogInformation(
                "Usuario Cliente Development creado: {Email} (para validar ownership de pedidos)",
                DevClienteEmail);
        }

        if (env.IsDevelopment() && !await db.Clientes.AnyAsync())
        {
            var usuarioCliente = await db.Usuarios.FirstOrDefaultAsync(u => u.Email == DevClienteEmail);
            db.Clientes.AddRange(
                new Cliente
                {
                    Nombre = "Cliente Dev",
                    Telefono = "1111111111",
                    Email = DevClienteEmail,
                    Visitas = 0,
                    UsuarioId = usuarioCliente?.Id,
                    Activo = true
                },
                new Cliente
                {
                    Nombre = "Walk-in Mostrador",
                    Telefono = "2222222222",
                    Email = null,
                    Visitas = 4,
                    UsuarioId = null,
                    Activo = true
                });
            await db.SaveChangesAsync();
            logger.LogInformation("Clientes seed Development aplicados (perfil vinculado + walk-in con Visitas=4 para RN-05)");
        }

        if (env.IsDevelopment() && !await db.Empleados.AnyAsync())
        {
            var usuarioEmpleado = await db.Usuarios.FirstOrDefaultAsync(u => u.Email == DevEmpleadoEmail);
            var puestoMozo = await db.Puestos.FirstAsync(p => p.Nombre == "Mozo");
            db.Empleados.Add(new Empleado
            {
                Nombre = "Empleado Dev",
                PuestoId = puestoMozo.Id,
                Telefono = "3333333333",
                TarifaHora = 2500m,
                HorasTrabajadas = 0m,
                UsuarioId = usuarioEmpleado?.Id,
                Activo = true
            });
            await db.SaveChangesAsync();
            logger.LogInformation(
                "Empleado seed Development aplicado (perfil vinculado a {Email} para RF-06 / RN-07)",
                DevEmpleadoEmail);
        }

        if (env.IsDevelopment())
        {
            await SeedProductosMenuAsync(db, logger);
        }

        if (env.IsDevelopment())
            await SeedPromocionesEjemploAsync(db, logger);
    }

    /// <summary>
    /// Promociones de ejemplo. No crea clientes ni pedidos.
    /// Generales: las ve cualquier pedido. Exclusivas: solo si la ficha cumple el múltiplo.
    /// cliente@patioelolvidado.local ve «Por cada compra» con al menos un pedido Cobrado
    /// (todo entero mayor o igual a 1 es múltiplo de 1). Comida en 5, 10, 15… Picada en 3, 6, 9…
    /// </summary>
    /// <summary>Catálogo de menú alineado a Script-BD-Patio-El-Olvidado.sql (imágenes en /fotos/menu).</summary>
    private static async Task SeedProductosMenuAsync(AppDbContext db, ILogger logger)
    {
        var filas = new (string Nombre, string Descripcion, decimal Precio, string Categoria, string? Imagen, string Etiquetas)[]
        {
            ("Empanada de carne", "Empanada criolla al horno", 2200m, "Entradas", "/fotos/menu/empanadas.jpg", "clasico,horno"),
            ("Milanesa napolitana", "Con papas fritas", 9800m, "Platos", "/fotos/menu/mila-napo.jpg", "clasico"),
            ("Limonada", "Natural con menta", 3500m, "Bebidas", "/fotos/menu/limonada.jpg", "fresco,sin alcohol"),
            ("Provoleta", "A la parrilla con oregano", 5200m, "Entradas", "/fotos/menu/provoleta.jpg", "parrilla,vegetariano"),
            ("Tabla de quesos", "Quesos y fiambres para compartir", 8200m, "Entradas", "/fotos/menu/picada.jpg", "compartir"),
            ("Bife de chorizo", "Con guarnicion a eleccion", 15800m, "Platos", "/fotos/menu/bife-chorizo.jpg", "parrilla"),
            ("Noquis con tuco", "Pasta casera con salsa de tomate", 8900m, "Platos", "/fotos/menu/noquis.jpg", "pasta"),
            ("Ensalada mixta", "Lechuga, tomate y cebolla", 6200m, "Platos", "/fotos/menu/ensalada-mixta.jpg", "fresco,vegetariano"),
            ("Flan casero", "Con dulce de leche y crema", 3600m, "Postres", "/fotos/menu/flan-casero.jpg", "dulce"),
            ("Cafe", "Espresso", 2200m, "Bebidas", "/fotos/menu/cafe.jpg", "caliente"),
            ("Fernet con cola", "Vaso largo", 5200m, "Bebidas", "/fotos/menu/jarra-fernet.webp", "alcohol"),
            ("Cerveza rubia", "Lata 473 ml", 4000m, "Bebidas", "/fotos/menu/lata-brahma.jpg", "alcohol"),
            ("Milanesa a caballo", "Con papas fritas y huevo frito", 10800m, "Platos", "/fotos/menu/mila-caballo.jpg", "clasico"),
            ("Milanesa con pure", "Con pure casero", 10200m, "Platos", "/fotos/menu/mila-pure.jpg", "clasico"),
            ("Asado", "Parrilla de cortes varios", 17200m, "Platos", "/fotos/menu/asado.jpg", "parrilla,compartir"),
            ("Locro", "Locro tradicional", 9800m, "Platos", "/fotos/menu/locro.jpg", "clasico"),
            ("Hamburguesa", "Hamburguesa completa", 8200m, "Platos", "/fotos/menu/hamburguesa.jpg", "clasico"),
            ("Pizza muzzarella", "Pizza a la piedra", 10800m, "Platos", "/fotos/menu/pizza.jpg", "clasico"),
            ("Pizza re loca", "Especial de la casa", 11200m, "Platos", "/fotos/menu/pizza-re-loca.jpg", "clasico"),
            ("Pizza re loca 2 sabores", "Dos gustos a eleccion", 12800m, "Platos", "/fotos/menu/pizza-re-loca-2.jpg", "clasico"),
            ("Pizza re loca 4 sabores", "Cuatro gustos a eleccion", 14800m, "Platos", "/fotos/menu/pizza-re-loca-4.jpg", "clasico"),
            ("Sandwich de milanesa", "En pan francés", 6800m, "Platos", "/fotos/menu/sandwich-milanesa.jpg", "clasico"),
            ("Sandwich de lomo", "Con tomate y lechuga", 8500m, "Platos", "/fotos/menu/sandwich-lomo.jpg", "clasico"),
            ("Budin de pan", "Casero con dulce", 3200m, "Postres", "/fotos/menu/budin-pan.jpg", "dulce"),
            ("Helado", "Porcion de helado", 4000m, "Postres", "/fotos/menu/helado.jpg", "dulce"),
            ("Jarra Gancia", "Jarra para compartir", 8500m, "Bebidas", "/fotos/menu/jarra-gancia.jpg", "alcohol"),
            ("Jarra Sky", "Jarra para compartir", 8500m, "Bebidas", "/fotos/menu/jarra-sky.jpg", "alcohol"),
            ("Brahma", "Cerveza rubia 1 L", 4800m, "Bebidas", "/fotos/menu/brahma.jpg", "alcohol"),
            ("Cerveza Santa Fe", "Lata o botella", 4200m, "Bebidas", "/fotos/menu/santa-fe.jpg", "alcohol"),
            ("Sangria", "Copa de sangria", 5800m, "Bebidas", "/fotos/menu/sangria.jpg", "alcohol"),
            ("Whisky", "Vaso", 6800m, "Bebidas", "/fotos/menu/whisky.jpg", "alcohol"),
            ("Soda", "Sifon o botella", 2400m, "Bebidas", "/fotos/menu/soda.jpg", "sin alcohol"),
            ("Agua mineral 500 ml", "Botella", 1800m, "Bebidas", "/fotos/menu/agua-500.jpg", "sin alcohol"),
            ("Agua mineral 1,5 L", "Botella", 2600m, "Bebidas", "/fotos/menu/agua-1-5l.jpg", "sin alcohol"),
            ("Aquarius limonada 1,5 L", "Gaseosa sabor limonada", 3400m, "Bebidas", "/fotos/menu/aquarius-limonada.jpg", "sin alcohol"),
            ("Aquarius manzana 1,5 L", "Gaseosa sabor manzana", 3400m, "Bebidas", "/fotos/menu/aquarius-manzana.jpg", "sin alcohol"),
            ("Aquarius naranja 1,5 L", "Gaseosa sabor naranja", 3400m, "Bebidas", "/fotos/menu/aquarius-naranja.jpg", "sin alcohol"),
            ("Aquarius pera 1,5 L", "Gaseosa sabor pera", 3400m, "Bebidas", "/fotos/menu/aquarius-pera.jpg", "sin alcohol"),
            ("Aquarius pomelo 1,5 L", "Gaseosa sabor pomelo", 3400m, "Bebidas", "/fotos/menu/aquarius-pomelo.jpg", "sin alcohol"),
            ("Aquarius uva 1,5 L", "Gaseosa sabor uva", 3400m, "Bebidas", "/fotos/menu/aquarius-uva.jpg", "sin alcohol"),
            ("Coca-Cola 1,25 L", "Gaseosa", 3600m, "Bebidas", "/fotos/menu/coca-1-25.jpg", "sin alcohol"),
            ("Coca-Cola 1,5 L", "Gaseosa", 4000m, "Bebidas", "/fotos/menu/coca-1-5.jpg", "sin alcohol"),
            ("Coca-Cola Zero 1,5 L", "Gaseosa sin azucar", 4000m, "Bebidas", "/fotos/menu/coca-zero-1-5.jpg", "sin alcohol"),
            ("Fanta 1,25 L", "Gaseosa sabor naranja", 3600m, "Bebidas", "/fotos/menu/fanta-1-25.webp", "sin alcohol"),
            ("Sprite 1,25 L", "Gaseosa lima-limon", 3600m, "Bebidas", "/fotos/menu/sprite-1-25.webp", "sin alcohol"),
            ("Sprite 1,5 L", "Gaseosa lima-limon", 4000m, "Bebidas", "/fotos/menu/sprite-1-5.jpg", "sin alcohol"),
            ("Vino Estancia Mendoza 750 ml", "Tinto", 10800m, "Bebidas", "/fotos/menu/vino-estancia-mendoza.jpg", "alcohol"),
            ("Vino Estate Malbec 750 ml", "Malbec", 11800m, "Bebidas", "/fotos/menu/vino-estate-malbec.jpg", "alcohol"),
            ("Vino Rutini Malbec 750 ml", "Malbec premium", 15200m, "Bebidas", "/fotos/menu/vino-rutini-malbec.jpg", "alcohol"),
            ("Vino dulce Alma Mora", "Tinto dulce", 9200m, "Bebidas", "/fotos/menu/vino-alma-mora.jpg", "alcohol"),
            ("Vino dulce Santa Julia", "Tinto dulce", 8800m, "Bebidas", "/fotos/menu/vino-santa-julia.jpg", "alcohol"),
            ("Espumante Estancia Mendoza", "Brut", 10200m, "Bebidas", "/fotos/menu/espumante-estancia-mendoza.jpg", "alcohol"),
        };

        var existentes = await db.Productos.ToListAsync();
        var porNombre = existentes
            .GroupBy(p => p.Nombre, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

        var altas = 0;
        var fotos = 0;
        var precios = 0;
        foreach (var f in filas)
        {
            if (f.Nombre.StartsWith("TESTER-", StringComparison.OrdinalIgnoreCase))
                continue;

            if (!porNombre.TryGetValue(f.Nombre, out var actual))
            {
                db.Productos.Add(new Producto
                {
                    Nombre = f.Nombre,
                    Descripcion = f.Descripcion,
                    Precio = f.Precio,
                    Categoria = f.Categoria,
                    Imagen = f.Imagen,
                    Etiquetas = f.Etiquetas,
                    Activo = true
                });
                altas++;
                continue;
            }

            if (!actual.Activo)
                continue;

            if (actual.Precio != f.Precio)
            {
                actual.Precio = f.Precio;
                precios++;
            }

            var imagenActual = actual.Imagen ?? string.Empty;
            if (string.IsNullOrWhiteSpace(imagenActual)
                || imagenActual.Contains("placehold.co", StringComparison.OrdinalIgnoreCase)
                || !imagenActual.StartsWith("/fotos/menu/", StringComparison.OrdinalIgnoreCase))
            {
                actual.Imagen = f.Imagen;
                fotos++;
            }
        }

        if (altas > 0 || fotos > 0 || precios > 0)
            await db.SaveChangesAsync();

        logger.LogInformation(
            "Productos seed Development: {Altas} altas, {Precios} precios, {Fotos} imágenes, catálogo {Count} ítems",
            altas,
            precios,
            fotos,
            filas.Length);
    }

    private static async Task SeedPromocionesEjemploAsync(AppDbContext db, ILogger logger)
    {
        var ejemplos = new[]
        {
            new Promocion
            {
                Nombre = "Cada 5 compras: comida",
                Descripcion = "Se activa cada 5 pedidos cobrados, en el salón o para llevar. No cambia el total del pedido.",
                Tipo = PromocionTipo.Comida,
                Alcance = PromocionAlcance.Cliente,
                ComprasCada = 5,
                VigenteDesde = new DateOnly(2026, 1, 1),
                VigenteHasta = new DateOnly(2028, 12, 31),
                Activo = true
            },
            new Promocion
            {
                Nombre = "Por cada compra",
                Descripcion = "Te corresponde cada vez que el local te cobra un pedido, en el salón o para llevar. El precio del pedido sigue igual.",
                Tipo = PromocionTipo.Bebida,
                Alcance = PromocionAlcance.Cliente,
                ComprasCada = 1,
                VigenteDesde = new DateOnly(2026, 1, 1),
                VigenteHasta = new DateOnly(2028, 12, 31),
                Activo = true
            },
            new Promocion
            {
                Nombre = "Cada 3 compras: picada",
                Descripcion = "Se activa cada 3 pedidos cobrados, en el salón o para llevar. No cambia el total del pedido.",
                Tipo = PromocionTipo.Picada,
                Alcance = PromocionAlcance.Cliente,
                ComprasCada = 3,
                VigenteDesde = new DateOnly(2026, 1, 1),
                VigenteHasta = new DateOnly(2028, 12, 31),
                Activo = true
            },
            new Promocion
            {
                Nombre = "Cortesía de la casa",
                Descripcion = "El local la ofrece a cualquier cliente, sea tu primera visita o ya hayas comprado. Queda anotada en el pedido y el precio sigue igual.",
                Tipo = PromocionTipo.ComidaYBebida,
                Alcance = PromocionAlcance.General,
                ComprasCada = 1,
                VigenteDesde = new DateOnly(2026, 1, 1),
                VigenteHasta = new DateOnly(2028, 12, 31),
                Activo = true
            },
            new Promocion
            {
                Nombre = "Menú de la casa",
                Descripcion = "También es para cualquier cliente. La ves aunque todavía no te corresponda una por cantidad de compras. El precio del pedido sigue igual.",
                Tipo = PromocionTipo.Comida,
                Alcance = PromocionAlcance.General,
                ComprasCada = 1,
                VigenteDesde = new DateOnly(2026, 1, 1),
                VigenteHasta = new DateOnly(2028, 12, 31),
                Activo = true
            }
        };

        var textosViejos = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["Por cada compra"] = "Cada compra: bebida",
            ["Cortesía de la casa"] = "Para todos: cortesía",
            ["Menú de la casa"] = "Para todos: menú de la casa"
        };

        var alineadas = 0;
        foreach (var ejemplo in ejemplos)
        {
            if (!textosViejos.TryGetValue(ejemplo.Nombre, out var nombreViejo))
                continue;
            var existente = await db.Promociones.FirstOrDefaultAsync(p => p.Nombre == nombreViejo);
            if (existente == null)
                continue;
            existente.Nombre = ejemplo.Nombre;
            existente.Descripcion = ejemplo.Descripcion;
            alineadas++;
        }

        var agregadas = 0;
        foreach (var ejemplo in ejemplos)
        {
            if (await db.Promociones.AnyAsync(p => p.Nombre == ejemplo.Nombre))
                continue;
            db.Promociones.Add(ejemplo);
            agregadas++;
        }

        if (agregadas == 0 && alineadas == 0)
            return;

        await db.SaveChangesAsync();
        await AsignarComidasDePromocionesNuevasAsync(db);
        logger.LogInformation(
            "Promociones de ejemplo Development: {Nuevas} nuevas, {Alineadas} textos alineados.",
            agregadas,
            alineadas);
    }

    /// <summary>
    /// Asigna la comida de ejemplo solo a promociones recién creadas que todavía no tienen producto.
    /// No reescribe filas ya existentes.
    /// </summary>
    private static async Task AsignarComidasDePromocionesNuevasAsync(AppDbContext db)
    {
        var pares = new (string Promocion, string Producto)[]
        {
            ("Cada 5 compras: comida", "Milanesa napolitana"),
            ("Cada 5 compras: comida", "Bife de chorizo"),
            ("Cada 5 compras: comida", "Noquis con tuco"),
            ("Por cada compra", "Limonada"),
            ("Por cada compra", "Cafe"),
            ("Por cada compra", "Cerveza rubia"),
            ("Cada 3 compras: picada", "Provoleta"),
            ("Cada 3 compras: picada", "Tabla de quesos"),
            ("Cortesía de la casa", "Empanada de carne"),
            ("Cortesía de la casa", "Fernet con cola"),
            ("Menú de la casa", "Milanesa napolitana"),
            ("Menú de la casa", "Limonada")
        };

        var nombresPromo = pares.Select(p => p.Promocion).Distinct().ToList();
        var promociones = await db.Promociones
            .Include(p => p.Productos)
            .Where(p => nombresPromo.Contains(p.Nombre))
            .ToListAsync();
        var vacias = promociones
            .Where(p => p.Productos.Count == 0)
            .Select(p => p.Id)
            .ToHashSet();
        var productos = await db.Productos
            .Where(p => p.Activo)
            .ToListAsync();

        var agrego = false;
        foreach (var (nombrePromo, nombreProducto) in pares)
        {
            var promocion = promociones.FirstOrDefault(p => p.Nombre == nombrePromo);
            var producto = productos.FirstOrDefault(p => p.Nombre == nombreProducto);
            if (promocion is null || producto is null)
                continue;
            if (!vacias.Contains(promocion.Id))
                continue;
            if (promocion.Productos.Any(x => x.ProductoId == producto.Id))
                continue;

            promocion.Productos.Add(new PromocionProducto
            {
                PromocionId = promocion.Id,
                ProductoId = producto.Id
            });
            agrego = true;
        }

        if (agrego)
            await db.SaveChangesAsync();
    }

    private const string HistoriaSemillaTitulo = "Patio El Olvidado — Tradición cordobesa";

    private const string HistoriaSemillaTexto = """
# Nuestros orígenes

Patio El Olvidado nació con la idea de recuperar la cocina casera argentina en un espacio que invite a quedarse: mesas largas, charla despacito y el aroma del asado o el locro según la estación.

# El patio, corazón del local

El nombre no es casualidad. Rodeado de madera y luces cálidas, el patio concentra lo mejor de las noches cordobesas: buena comida, mates y cerveza bien fría después del trabajo.

[img:/fotos/Patio.jpg|Vista del patio]

[img:/fotos/Patio2.jpg|Mesas bajo las luces]

# Cuando cae la noche

Al anochecer el ambiente cambia: las luces prenden, sube la música baja y el patio se llena de familias, amigos y vecinos que vuelven una y otra vez.

[img:/fotos/Patio-noche.jpg|El patio de noche]

# Cocina de autor, sabor de siempre

Preparamos empanadas, milanesas, pastas, pizzas y platos de parrilla con ingredientes frescos y recetas que pasan de generación en generación. Cada plato busca el equilibrio entre lo tradicional y lo que hoy esperás encontrar en un restaurante de barrio con calidad.

# Te esperamos

Reservá tu mesa, hacé tu pedido desde la carta digital o pasá sin avisar: en Patio El Olvidado siempre hay un lugar para quien quiere comer bien y sentirse en casa.
""";
}
