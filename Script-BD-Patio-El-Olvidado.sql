CREATE DATABASE ElOlvidado;
GO

USE ElOlvidado;
GO

-- =========================
-- Autenticaci?n (MVP)
-- =========================

CREATE TABLE Roles (
    Id INT PRIMARY KEY IDENTITY(1,1),
    Nombre NVARCHAR(50) NOT NULL UNIQUE,
    Descripcion NVARCHAR(200) NULL
);

CREATE TABLE Permisos (
    Id INT PRIMARY KEY IDENTITY(1,1),
    Codigo NVARCHAR(80) NOT NULL UNIQUE,
    Nombre NVARCHAR(100) NOT NULL,
    Descripcion NVARCHAR(200) NULL
);

CREATE TABLE RolPermisos (
    RolId INT NOT NULL,
    PermisoId INT NOT NULL,
    PRIMARY KEY (RolId, PermisoId),
    FOREIGN KEY (RolId) REFERENCES Roles(Id),
    FOREIGN KEY (PermisoId) REFERENCES Permisos(Id)
);

CREATE TABLE Usuarios (
    Id INT PRIMARY KEY IDENTITY(1,1),
    Nombre NVARCHAR(100) NOT NULL,
    Email NVARCHAR(150) NOT NULL,
    PasswordHash NVARCHAR(255) NULL,
    GoogleSub NVARCHAR(128) NULL,
    AuthProvider NVARCHAR(20) NOT NULL CONSTRAINT DF_Usuarios_AuthProvider DEFAULT (N'Local'),
    RolId INT NOT NULL,
    Estado NVARCHAR(30) NOT NULL CONSTRAINT DF_Usuarios_Estado DEFAULT (N'Activo'),
    UltimoAcceso DATETIME2 NULL,
    IntentosFallidos INT NOT NULL CONSTRAINT DF_Usuarios_Intentos DEFAULT (0),
    BloqueadoHasta DATETIME2 NULL,
    CONSTRAINT UX_Usuarios_Email UNIQUE (Email),
    CONSTRAINT FK_Usuarios_Roles FOREIGN KEY (RolId) REFERENCES Roles(Id) ON DELETE NO ACTION,
    CONSTRAINT CK_Usuarios_Estado CHECK (Estado IN (N'Activo', N'Inactivo', N'Bloqueado')),
    CONSTRAINT CK_Usuarios_AuthProvider CHECK (AuthProvider IN (N'Local', N'Google', N'LocalAndGoogle')),
    CONSTRAINT CK_Usuarios_Password_PorProvider CHECK (
        AuthProvider NOT IN (N'Local', N'LocalAndGoogle') OR PasswordHash IS NOT NULL)
);

CREATE INDEX IX_Usuarios_RolId ON Usuarios(RolId);
CREATE INDEX IX_Usuarios_Estado ON Usuarios(Estado);
CREATE UNIQUE INDEX UX_Usuarios_GoogleSub ON Usuarios(GoogleSub) WHERE GoogleSub IS NOT NULL;

-- Login Google: alter idempotente sobre Usuarios ya existentes (EnsureCreated / BD previa).
-- Backfill: AuthProvider = Local (DEFAULT al ADD + UPDATE), GoogleSub NULL, PasswordHash intacto.
-- EXEC: columnas nuevas no se enlazan en el mismo batch estático.
IF OBJECT_ID(N'dbo.Usuarios', N'U') IS NOT NULL
BEGIN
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
END

CREATE TABLE RefreshTokens (
    Id INT PRIMARY KEY IDENTITY(1,1),
    UsuarioId INT NOT NULL,
    Token NVARCHAR(500) NOT NULL UNIQUE,
    ExpiresAt DATETIME2 NOT NULL,
    CreatedAt DATETIME2 NOT NULL,
    RevokedAt DATETIME2 NULL,
    ReplacedByToken NVARCHAR(500) NULL,
    FOREIGN KEY (UsuarioId) REFERENCES Usuarios(Id) ON DELETE CASCADE
);

CREATE TABLE PasswordResetTokens (
    Id INT PRIMARY KEY IDENTITY(1,1),
    UsuarioId INT NOT NULL,
    Token NVARCHAR(500) NOT NULL UNIQUE,
    ExpiresAt DATETIME2 NOT NULL,
    CreatedAt DATETIME2 NOT NULL,
    UsedAt DATETIME2 NULL,
    FOREIGN KEY (UsuarioId) REFERENCES Usuarios(Id) ON DELETE CASCADE
);

-- Seed roles
INSERT INTO Roles (Nombre, Descripcion) VALUES
(N'Admin', N'Administrador del sistema'),
(N'Empleado', N'Empleado del restaurante'),
(N'Cliente', N'Cliente');

-- =========================
-- Dominio operativo (legado / MVP futuro)
-- =========================

-- Tabla Clientes (RF-05 / CU05 ? modelo can?nico; reemplaza legado id_cliente)
CREATE TABLE Clientes (
    Id INT PRIMARY KEY IDENTITY(1,1),
    Nombre NVARCHAR(100) NOT NULL,
    Telefono NVARCHAR(30) NOT NULL,
    Email NVARCHAR(150) NULL,
    Visitas INT NOT NULL CONSTRAINT DF_Clientes_Visitas DEFAULT (0),
    UsuarioId INT NULL,                       -- opcional: usuario rol Cliente
    Activo BIT NOT NULL CONSTRAINT DF_Clientes_Activo DEFAULT (1),
    CONSTRAINT FK_Clientes_Usuarios FOREIGN KEY (UsuarioId) REFERENCES Usuarios(Id) ON DELETE SET NULL,
    CONSTRAINT CK_Clientes_Visitas CHECK (Visitas >= 0)
);
CREATE INDEX IX_Clientes_Telefono ON Clientes(Telefono);
CREATE UNIQUE INDEX IX_Clientes_Email ON Clientes(Email) WHERE Email IS NOT NULL;
CREATE UNIQUE INDEX IX_Clientes_UsuarioId ON Clientes(UsuarioId) WHERE UsuarioId IS NOT NULL;

-- Tabla Ambientes (catalogo fijo; sin Activo, sin ABM, sin ROWVERSION)
CREATE TABLE Ambientes (
    Id INT NOT NULL IDENTITY(1,1),
    Nombre NVARCHAR(100) NOT NULL,
    CapacidadMaxima INT NOT NULL,
    CONSTRAINT PK_Ambientes PRIMARY KEY (Id),
    CONSTRAINT CK_Ambientes_CapacidadMaxima CHECK (CapacidadMaxima = 100)
);
CREATE UNIQUE INDEX UX_Ambientes_Nombre ON Ambientes(Nombre);

INSERT INTO Ambientes (Nombre, CapacidadMaxima) VALUES
(N'Ambiente 1', 100),
(N'Ambiente 2', 100);

-- Tabla Mesas (CU08; Admin alta y edicion; sin Activo ni baja)
CREATE TABLE Mesas (
    Id INT NOT NULL IDENTITY(1,1),
    Numero INT NOT NULL,
    Capacidad INT NOT NULL,
    Ubicacion NVARCHAR(100) NULL,
    AmbienteId INT NOT NULL,
    CONSTRAINT PK_Mesas PRIMARY KEY (Id),
    CONSTRAINT CK_Mesas_Capacidad CHECK (Capacidad > 0),
    CONSTRAINT FK_Mesas_Ambientes FOREIGN KEY (AmbienteId) REFERENCES Ambientes(Id) ON DELETE NO ACTION
);
CREATE UNIQUE INDEX IX_Mesas_Numero ON Mesas(Numero);
CREATE INDEX IX_Mesas_AmbienteId ON Mesas(AmbienteId);

INSERT INTO Mesas (Numero, Capacidad, AmbienteId)
SELECT v.Numero, v.Capacidad, a.Id
FROM (VALUES (1, 2), (2, 4), (3, 4), (4, 6)) AS v(Numero, Capacidad)
INNER JOIN Ambientes a ON a.Nombre = N'Ambiente 1';

-- Tabla Puestos (catalogo fijo de puestos de empleados; sin Activo ni ABM)
CREATE TABLE Puestos (
    Id INT NOT NULL IDENTITY(1,1),
    Nombre NVARCHAR(100) NOT NULL,
    CONSTRAINT PK_Puestos PRIMARY KEY (Id)
);
CREATE UNIQUE INDEX UX_Puestos_Nombre ON Puestos(Nombre);

INSERT INTO Puestos (Nombre) VALUES
(N'Mozo'),
(N'Moza'),
(N'Cocinero'),
(N'Cajera'),
(N'Cocinera'),
(N'Bachero'),
(N'Encargado'),
(N'Pastelera'),
(N'Ayudante de cocina');

-- Tabla Empleados (RF-06 / CU06 ? modelo can?nico; reemplaza legado snake_case)
CREATE TABLE Empleados (
    Id INT PRIMARY KEY IDENTITY(1,1),
    Nombre NVARCHAR(100) NOT NULL,
    PuestoId INT NULL,                        -- FK opcional legado; obligatorio en altas nuevas
    Telefono NVARCHAR(30) NULL,
    TarifaHora DECIMAL(10,2) NOT NULL,
    HorasTrabajadas DECIMAL(10,4) NOT NULL CONSTRAINT DF_Empleados_Horas DEFAULT (0),
    UsuarioId INT NULL,                       -- opcional, único: puede referenciar cualquier rol; al cambiar de rol la ficha sigue vinculada
    Activo BIT NOT NULL CONSTRAINT DF_Empleados_Activo DEFAULT (1),
    CONSTRAINT FK_Empleados_Usuarios FOREIGN KEY (UsuarioId) REFERENCES Usuarios(Id) ON DELETE SET NULL,
    CONSTRAINT FK_Empleados_Puestos FOREIGN KEY (PuestoId) REFERENCES Puestos(Id) ON DELETE NO ACTION,
    CONSTRAINT CK_Empleados_TarifaHora CHECK (TarifaHora > 0),
    CONSTRAINT CK_Empleados_HorasTrabajadas CHECK (HorasTrabajadas >= 0)
);
CREATE INDEX IX_Empleados_Nombre ON Empleados(Nombre);
CREATE UNIQUE INDEX IX_Empleados_UsuarioId ON Empleados(UsuarioId) WHERE UsuarioId IS NOT NULL;
CREATE INDEX IX_Empleados_PuestoId ON Empleados(PuestoId);

-- Tabla Fichajes (RF-06 ? sustituye sem?ntica de Turnos legado)
CREATE TABLE Fichajes (
    Id INT PRIMARY KEY IDENTITY(1,1),
    EmpleadoId INT NOT NULL,
    EntradaUtc DATETIME2 NOT NULL,
    SalidaUtc DATETIME2 NULL,
    Horas DECIMAL(10,4) NULL,
    Tipo NVARCHAR(10) NOT NULL CONSTRAINT DF_Fichajes_Tipo DEFAULT (N'Reloj'),
    CONSTRAINT FK_Fichajes_Empleados FOREIGN KEY (EmpleadoId) REFERENCES Empleados(Id),
    CONSTRAINT CK_Fichajes_Tipo CHECK (Tipo IN (N'Reloj', N'Manual')),
    CONSTRAINT CK_Fichajes_ManualCerrado CHECK (Tipo <> N'Manual' OR (SalidaUtc IS NOT NULL AND Horas IS NOT NULL AND Horas > 0))
);
CREATE INDEX IX_Fichajes_EmpleadoId ON Fichajes(EmpleadoId);
CREATE INDEX IX_Fichajes_EntradaUtc ON Fichajes(EntradaUtc);

-- Tabla Liquidaciones (RF-06 ? c?lculo interno MVP; sin AFIP/PDF)
CREATE TABLE Liquidaciones (
    Id INT PRIMARY KEY IDENTITY(1,1),
    EmpleadoId INT NOT NULL,
    PeriodoDesde DATE NOT NULL,
    PeriodoHasta DATE NOT NULL,
    Horas DECIMAL(10,4) NOT NULL,
    TarifaHoraSnapshot DECIMAL(10,2) NOT NULL,
    Monto DECIMAL(10,2) NOT NULL,
    GeneradaEnUtc DATETIME2 NOT NULL CONSTRAINT DF_Liquidaciones_Generada DEFAULT (SYSUTCDATETIME()),
    GeneradaPorUsuarioId INT NOT NULL,
    CONSTRAINT FK_Liquidaciones_Empleados FOREIGN KEY (EmpleadoId) REFERENCES Empleados(Id),
    CONSTRAINT FK_Liquidaciones_Usuarios FOREIGN KEY (GeneradaPorUsuarioId) REFERENCES Usuarios(Id),
    CONSTRAINT CK_Liquidaciones_Horas CHECK (Horas >= 0),
    CONSTRAINT CK_Liquidaciones_Monto CHECK (Monto >= 0)
);
CREATE INDEX IX_Liquidaciones_EmpleadoId ON Liquidaciones(EmpleadoId);

-- Tabla Productos (RF-02 / CU02 - reemplaza legado Menus)
CREATE TABLE Productos (
    Id INT PRIMARY KEY IDENTITY(1,1),
    Nombre NVARCHAR(100) NOT NULL,
    Descripcion NVARCHAR(500) NULL,
    Precio DECIMAL(10,2) NOT NULL,
    Categoria NVARCHAR(50) NOT NULL,
    Imagen NVARCHAR(500) NULL,
    Etiquetas NVARCHAR(300) NULL,
    Activo BIT NOT NULL CONSTRAINT DF_Productos_Activo DEFAULT (1)
);

CREATE INDEX IX_Productos_Categoria ON Productos(Categoria);
CREATE INDEX IX_Productos_Nombre ON Productos(Nombre);

-- Tabla Pedidos (RF-03 / CU03 ? modelo can?nico; RF-05 FK Cliente)
-- Estado: EnPreparacion | Listo | Entregado | Cobrado | Cancelado
-- EstadoAntesDeCobrado: interno (EnPreparacion | Listo | Entregado); no va a PedidoDto
-- MesaId: INT NULL. Legado. Pedidos nuevos ya no usan mesa (MesaId null). Local legado puede conservar mesa; ParaLlevar nunca lleva mesa.
-- Personas: INT NULL. Local nuevo 1..100; Local legado puede quedar NULL. ParaLlevar siempre NULL. Sin backfill. Sin índice. Sin FK.
-- BD ya existente: este CREATE no se reejecuta. Parche idempotente en DbSeeder:
--   1) ALTER EstadoAntesDeCobrado  2) backfill Listo/Entregado con saldo <= 0.01  3) CHECKs
--   4) ALTER MesaId  5) FK_Pedidos_Mesas  6) IX_Pedidos_MesaId  7) CK_Pedidos_MesaPorTipo
--   8) ALTER Personas  9) CK_Pedidos_Personas  10) CK_Pedidos_PersonasPorTipo
--   11) CK_Pedidos_EstadoAntesDeCobrado: DROP/ADD si el CHECK viejo no incluye EnPreparacion. Sin backfill.
--   Sin UNIQUE de mesa. Sin backfill de MesaId ni de Personas.
CREATE TABLE Pedidos (
    Id INT PRIMARY KEY IDENTITY(1,1),
    Tipo NVARCHAR(20) NOT NULL,              -- Local | ParaLlevar
    Estado NVARCHAR(30) NOT NULL,            -- EnPreparacion | Listo | Entregado | Cobrado | Cancelado
    EstadoAntesDeCobrado NVARCHAR(30) NULL,  -- interno: EnPreparacion | Listo | Entregado al pasar a Cobrado
    Subtotal DECIMAL(10,2) NOT NULL,
    Total DECIMAL(10,2) NOT NULL,
    ClienteId INT NULL,
    VisitaContabilizada BIT NOT NULL CONSTRAINT DF_Pedidos_VisitaContabilizada DEFAULT (0),
    CreadoPorUsuarioId INT NOT NULL,
    FechaCreacion DATETIME2 NOT NULL CONSTRAINT DF_Pedidos_Fecha DEFAULT (SYSUTCDATETIME()),
    MesaId INT NULL,                         -- legado; altas nuevas NULL; ParaLlevar siempre NULL
    Personas INT NULL,                       -- Local 1..100; legado Local puede ser NULL; ParaLlevar siempre NULL
    CONSTRAINT FK_Pedidos_Usuarios FOREIGN KEY (CreadoPorUsuarioId) REFERENCES Usuarios(Id),
    CONSTRAINT FK_Pedidos_Clientes FOREIGN KEY (ClienteId) REFERENCES Clientes(Id) ON DELETE SET NULL,
    CONSTRAINT FK_Pedidos_Mesas FOREIGN KEY (MesaId) REFERENCES Mesas(Id) ON DELETE NO ACTION,
    CONSTRAINT CK_Pedidos_Estado CHECK (Estado IN (N'EnPreparacion', N'Listo', N'Entregado', N'Cobrado', N'Cancelado')),
    CONSTRAINT CK_Pedidos_EstadoAntesDeCobrado CHECK (EstadoAntesDeCobrado IS NULL OR EstadoAntesDeCobrado IN (N'EnPreparacion', N'Listo', N'Entregado')),
    CONSTRAINT CK_Pedidos_MesaPorTipo CHECK ((Tipo = N'ParaLlevar' AND MesaId IS NULL) OR (Tipo = N'Local')),
    CONSTRAINT CK_Pedidos_Personas CHECK (Personas IS NULL OR (Personas >= 1 AND Personas <= 100)),
    CONSTRAINT CK_Pedidos_PersonasPorTipo CHECK ((Tipo = N'ParaLlevar' AND Personas IS NULL) OR (Tipo = N'Local'))
);

CREATE INDEX IX_Pedidos_Estado ON Pedidos(Estado);
CREATE INDEX IX_Pedidos_FechaCreacion ON Pedidos(FechaCreacion);
CREATE INDEX IX_Pedidos_ClienteId ON Pedidos(ClienteId);
CREATE INDEX IX_Pedidos_MesaId ON Pedidos(MesaId) WHERE MesaId IS NOT NULL;

-- Tabla DetallePedidos
CREATE TABLE DetallePedidos (
    Id INT PRIMARY KEY IDENTITY(1,1),
    PedidoId INT NOT NULL,
    ProductoId INT NOT NULL,
    Cantidad INT NOT NULL,
    PrecioUnitario DECIMAL(10,2) NOT NULL,
    CONSTRAINT FK_DetallePedidos_Pedidos FOREIGN KEY (PedidoId) REFERENCES Pedidos(Id) ON DELETE CASCADE,
    CONSTRAINT FK_DetallePedidos_Productos FOREIGN KEY (ProductoId) REFERENCES Productos(Id),
    CONSTRAINT CK_DetallePedidos_Cantidad CHECK (Cantidad > 0)
);

-- Tabla Reservas (CU08). No crear Reservaciones: legado, no mapear en EF.
-- Ocupa por capacidad del ambiente (personas), no por mesas. Sin MesaId.
-- BD ya existente: este CREATE no se reejecuta. Parche idempotente en DbSeeder:
--   1) ADD AmbienteId NULL  2) backfill Mesas via Reservas.MesaId
--   3) backfill ReservaMesas -> Mesas.AmbienteId  4) abortar si queda NULL
--   5) AmbienteId NOT NULL + FK_Reservas_Ambientes + IX_Reservas_AmbienteId_Fecha
--   6) DROP ReservaMesas, EventoMesas y Reservas.MesaId
--   No borra filas de Reservas, Eventos, Mesas ni Pedidos.
CREATE TABLE Reservas (
    Id INT NOT NULL IDENTITY(1,1),
    ClienteId INT NOT NULL,
    AmbienteId INT NOT NULL,
    Fecha DATE NOT NULL,                         -- dia civil, no UTC
    HoraInicio TIME NOT NULL,
    HoraFin TIME NOT NULL,
    Personas INT NOT NULL,
    Estado NVARCHAR(30) NOT NULL,                -- Confirmada | Cancelada | Finalizada
    PedidoId INT NULL,                           -- pedido Cobrado: la Confirmada deja de ocupar cupo (RN-06)
    CreadoPorUsuarioId INT NOT NULL,
    FechaCreacion DATETIME2 NOT NULL CONSTRAINT DF_Reservas_FechaCreacion DEFAULT (SYSUTCDATETIME()),
    CONSTRAINT PK_Reservas PRIMARY KEY (Id),
    CONSTRAINT FK_Reservas_Clientes FOREIGN KEY (ClienteId) REFERENCES Clientes(Id) ON DELETE NO ACTION,
    CONSTRAINT FK_Reservas_Ambientes FOREIGN KEY (AmbienteId) REFERENCES Ambientes(Id) ON DELETE NO ACTION,
    CONSTRAINT FK_Reservas_Pedidos FOREIGN KEY (PedidoId) REFERENCES Pedidos(Id) ON DELETE NO ACTION,
    CONSTRAINT FK_Reservas_Usuarios FOREIGN KEY (CreadoPorUsuarioId) REFERENCES Usuarios(Id) ON DELETE NO ACTION,
    CONSTRAINT CK_Reservas_HoraFin CHECK (HoraFin > HoraInicio),
    CONSTRAINT CK_Reservas_Personas CHECK (Personas > 0 AND Personas <= 100)
);
CREATE INDEX IX_Reservas_AmbienteId_Fecha ON Reservas(AmbienteId, Fecha);
CREATE INDEX IX_Reservas_ClienteId ON Reservas(ClienteId);
CREATE INDEX IX_Reservas_PedidoId ON Reservas(PedidoId);

-- Tabla Eventos. Sin ReservaId. Sin DELETE fisico.
CREATE TABLE Eventos (
    Id INT NOT NULL IDENTITY(1,1),
    ClienteId INT NOT NULL,
    AmbienteId INT NOT NULL,
    Fecha DATE NOT NULL,                         -- dia civil, no UTC
    HoraInicio TIME NOT NULL,
    HoraFin TIME NOT NULL,
    Personas INT NOT NULL,
    Estado NVARCHAR(30) NOT NULL,                -- Confirmada | Cancelada | Finalizada
    CreadoPorUsuarioId INT NOT NULL,
    FechaCreacion DATETIME2 NOT NULL CONSTRAINT DF_Eventos_FechaCreacion DEFAULT (SYSUTCDATETIME()),
    CONSTRAINT PK_Eventos PRIMARY KEY (Id),
    CONSTRAINT FK_Eventos_Clientes FOREIGN KEY (ClienteId) REFERENCES Clientes(Id) ON DELETE NO ACTION,
    CONSTRAINT FK_Eventos_Ambientes FOREIGN KEY (AmbienteId) REFERENCES Ambientes(Id) ON DELETE NO ACTION,
    CONSTRAINT FK_Eventos_Usuarios FOREIGN KEY (CreadoPorUsuarioId) REFERENCES Usuarios(Id) ON DELETE NO ACTION,
    CONSTRAINT CK_Eventos_HoraFin CHECK (HoraFin > HoraInicio),
    CONSTRAINT CK_Eventos_Personas CHECK (Personas > 0 AND Personas <= 100),
    CONSTRAINT CK_Eventos_Estado CHECK (Estado IN (N'Confirmada', N'Cancelada', N'Finalizada'))
);
CREATE INDEX IX_Eventos_Fecha ON Eventos(Fecha);
CREATE INDEX IX_Eventos_AmbienteId_Fecha ON Eventos(AmbienteId, Fecha);
CREATE INDEX IX_Eventos_ClienteId ON Eventos(ClienteId);

-- Tabla Turnos (LEGADO ? no usar en EF; reemplazado por Fichajes RF-06)
CREATE TABLE Turnos (
    id_turno INT PRIMARY KEY IDENTITY(1,1),
    id_empleado INT,
    fecha DATE,
    hora_entrada TIME,
    hora_salida TIME
    -- FK legado a Empleados.id_empleado: omitida tras canonicizar Empleados
);

-- Tabla Envios (LEGADO ? delivery fuera de alcance MVP; no usar en EF)
CREATE TABLE Envios (
    id_envio INT PRIMARY KEY IDENTITY(1,1),
    id_pedido INT,
    direccion_entrega VARCHAR(255),
    fecha_envio DATE,
    hora_envio TIME,
    id_empleado INT, -- repartidor (legado)
    estado BIT, -- 1 en camino, 0 entregado
    FOREIGN KEY (id_pedido) REFERENCES Pedidos(Id)
);

-- Tabla HistorialClientes (LEGADO ? no usar en EF)
-- Fuente de verdad del historial de consumo (CU09) = Pedidos con ClienteId.
-- Se mantiene solo por compatibilidad de scripts antiguos; no escribir desde la API.
CREATE TABLE HistorialClientes (
    id_historial INT PRIMARY KEY IDENTITY(1,1),
    id_cliente INT,
    id_pedido INT,
    fecha DATE,
    monto_total DECIMAL(10,2),
    FOREIGN KEY (id_cliente) REFERENCES Clientes(Id),
    FOREIGN KEY (id_pedido) REFERENCES Pedidos(Id)
);

-- Tabla Caja (RN-08: un registro por dia UTC; totales por metodo)
CREATE TABLE Caja (
    Id INT PRIMARY KEY IDENTITY(1,1),
    Fecha DATE NOT NULL,
    TotalEfectivo DECIMAL(10,2) NOT NULL CONSTRAINT DF_Caja_Efectivo DEFAULT (0),
    TotalTarjeta DECIMAL(10,2) NOT NULL CONSTRAINT DF_Caja_Tarjeta DEFAULT (0),
    TotalTransferencia DECIMAL(10,2) NOT NULL CONSTRAINT DF_Caja_Transferencia DEFAULT (0)
);
CREATE UNIQUE INDEX IX_Caja_Fecha ON Caja(Fecha);

-- Tabla Pagos (RF-04 / CU04: cobros parciales / division de cuenta)
CREATE TABLE Pagos (
    Id INT PRIMARY KEY IDENTITY(1,1),
    PedidoId INT NOT NULL,
    Metodo NVARCHAR(30) NOT NULL,            -- Efectivo | Tarjeta | Transferencia
    Estado NVARCHAR(30) NOT NULL,            -- Completado | Anulado
    Monto DECIMAL(10,2) NOT NULL,
    FechaPago DATETIME2 NOT NULL CONSTRAINT DF_Pagos_Fecha DEFAULT (SYSUTCDATETIME()),
    CajaId INT NOT NULL,
    CONSTRAINT FK_Pagos_Pedidos FOREIGN KEY (PedidoId) REFERENCES Pedidos(Id),
    CONSTRAINT FK_Pagos_Caja FOREIGN KEY (CajaId) REFERENCES Caja(Id),
    CONSTRAINT CK_Pagos_Monto CHECK (Monto > 0)
);
CREATE INDEX IX_Pagos_PedidoId ON Pagos(PedidoId);

-- Tabla StockItems (Inventario). Sin FK a Productos. Sin semilla.
-- ProveedorId (proveedor habitual) y PrecioCompra no están en el CREATE publicado: ALTER idempotente después.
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

-- Tabla MovimientosStock (Inventario). Append-only. Sin semilla.
-- ProveedorId y PrecioCompra no están en el CREATE publicado: ALTER idempotente después.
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

-- Tabla Proveedores. Sin semilla, sin CUIT, sin ROWVERSION.
-- Se crea antes de la FK de MovimientosStock.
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
-- Opción de alta para minorista o compra ocasional. No asigna ítems existentes.
IF NOT EXISTS (SELECT 1 FROM Proveedores WHERE Nombre = N'Otro')
    INSERT INTO Proveedores (Nombre, Activo) VALUES (N'Otro', 1);

-- ProveedorId no está en el CREATE publicado de MovimientosStock.
-- El ALTER es seguro en una base nueva (COL_LENGTH) y en una que ya tiene la tabla.
IF COL_LENGTH(N'dbo.MovimientosStock', N'ProveedorId') IS NULL
    ALTER TABLE MovimientosStock ADD ProveedorId INT NULL;

-- EXEC: la columna se agrega en este mismo batch; el enlace del nombre no puede ser estático.
IF NOT EXISTS (
    SELECT 1 FROM sys.foreign_keys
    WHERE name = N'FK_MovimientosStock_Proveedores')
    EXEC(N'
        ALTER TABLE MovimientosStock ADD CONSTRAINT FK_MovimientosStock_Proveedores
            FOREIGN KEY (ProveedorId) REFERENCES Proveedores(Id) ON DELETE NO ACTION;
    ');

IF NOT EXISTS (
    SELECT 1 FROM sys.check_constraints
    WHERE name = N'CK_MovimientosStock_ProveedorSoloEntrada'
      AND parent_object_id = OBJECT_ID(N'dbo.MovimientosStock'))
    EXEC(N'
        ALTER TABLE MovimientosStock ADD CONSTRAINT CK_MovimientosStock_ProveedorSoloEntrada
            CHECK (ProveedorId IS NULL OR Tipo = N''Entrada'');
    ');

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'IX_MovimientosStock_ProveedorId'
      AND object_id = OBJECT_ID(N'dbo.MovimientosStock'))
    EXEC(N'
        CREATE INDEX IX_MovimientosStock_ProveedorId
            ON MovimientosStock(ProveedorId)
            WHERE ProveedorId IS NOT NULL;
    ');

-- ProveedorId no está en el CREATE publicado de StockItems.
-- El ALTER es seguro en una base nueva (COL_LENGTH) y en una que ya tiene la tabla.
-- Sin CHECK extra: el habitual puede apuntar a un proveedor luego dado de baja.
-- Sin UPDATE de filas existentes. Sin DELETE. Independiente de MovimientosStock.ProveedorId.
IF COL_LENGTH(N'dbo.StockItems', N'ProveedorId') IS NULL
    ALTER TABLE StockItems ADD ProveedorId INT NULL;

-- EXEC: la columna se agrega en este mismo batch; el enlace del nombre no puede ser estático.
IF NOT EXISTS (
    SELECT 1 FROM sys.foreign_keys
    WHERE name = N'FK_StockItems_Proveedores')
    EXEC(N'
        ALTER TABLE StockItems ADD CONSTRAINT FK_StockItems_Proveedores
            FOREIGN KEY (ProveedorId) REFERENCES Proveedores(Id) ON DELETE NO ACTION;
    ');

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'IX_StockItems_ProveedorId'
      AND object_id = OBJECT_ID(N'dbo.StockItems'))
    EXEC(N'
        CREATE INDEX IX_StockItems_ProveedorId
            ON StockItems(ProveedorId)
            WHERE ProveedorId IS NOT NULL;
    ');

-- PrecioCompra no está en el CREATE publicado de StockItems ni de MovimientosStock.
-- El ALTER es seguro en una base nueva (COL_LENGTH) y en una que ya tiene las tablas.
-- Sin DEFAULT distinto de NULL. Sin índice extra. Sin UPDATE de filas existentes. Sin backfill.
-- Históricos: Entrada con PrecioCompra NULL sigue válida.
IF COL_LENGTH(N'dbo.StockItems', N'PrecioCompra') IS NULL
    ALTER TABLE StockItems ADD PrecioCompra DECIMAL(10,2) NULL;

-- EXEC: la columna se agrega en este mismo batch; el enlace del nombre no puede ser estático.
IF NOT EXISTS (
    SELECT 1 FROM sys.check_constraints
    WHERE name = N'CK_StockItems_PrecioCompra'
      AND parent_object_id = OBJECT_ID(N'dbo.StockItems'))
    EXEC(N'
        ALTER TABLE StockItems ADD CONSTRAINT CK_StockItems_PrecioCompra
            CHECK (PrecioCompra IS NULL OR PrecioCompra > 0);
    ');

IF COL_LENGTH(N'dbo.MovimientosStock', N'PrecioCompra') IS NULL
    ALTER TABLE MovimientosStock ADD PrecioCompra DECIMAL(10,2) NULL;

IF NOT EXISTS (
    SELECT 1 FROM sys.check_constraints
    WHERE name = N'CK_MovimientosStock_PrecioCompra'
      AND parent_object_id = OBJECT_ID(N'dbo.MovimientosStock'))
    EXEC(N'
        ALTER TABLE MovimientosStock ADD CONSTRAINT CK_MovimientosStock_PrecioCompra
            CHECK (PrecioCompra IS NULL OR PrecioCompra > 0);
    ');

IF NOT EXISTS (
    SELECT 1 FROM sys.check_constraints
    WHERE name = N'CK_MovimientosStock_PrecioSoloEntrada'
      AND parent_object_id = OBJECT_ID(N'dbo.MovimientosStock'))
    EXEC(N'
        ALTER TABLE MovimientosStock ADD CONSTRAINT CK_MovimientosStock_PrecioSoloEntrada
            CHECK (PrecioCompra IS NULL OR Tipo = N''Entrada'');
    ');

-- Tabla Notificaciones. Sin semilla, sin ROWVERSION.
-- No altera StockItems ni MovimientosStock.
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

-- Tabla Promociones. Tipo y ComprasCada. Sin unicidad de Nombre, sin ROWVERSION.
-- Baja lógica: Activo = 0. No agrega columnas a Pedidos.
-- Filas previas: Tipo = Comida y ComprasCada = 5. No se borran.
-- Idempotente: crea la tabla si falta y agrega columnas si la base ya existía.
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

-- EXEC: las columnas pueden agregarse en este mismo batch.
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

-- Comidas incluidas. Si quedó ProductoId, se copia y se elimina la columna.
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

-- Vínculo cliente–promoción. Sin semilla: lo materializa la consulta del cliente.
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

-- Alcance Cliente | General. Filas previas quedan Cliente. No borra promociones.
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

-- Pedidos.PromocionId opcional. No cambia subtotal ni total.
IF OBJECT_ID(N'dbo.Pedidos', N'U') IS NOT NULL
   AND OBJECT_ID(N'dbo.Promociones', N'U') IS NOT NULL
   AND COL_LENGTH(N'dbo.Pedidos', N'PromocionId') IS NULL
    ALTER TABLE dbo.Pedidos ADD PromocionId INT NULL;
GO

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

-- Pedidos.Personas INT NULL. Sin backfill. Local legado puede quedar NULL. ParaLlevar siempre NULL.
-- Conserva MesaId, FK_Pedidos_Mesas, IX_Pedidos_MesaId y CK_Pedidos_MesaPorTipo. Sin índice nuevo. Sin FK nueva.
IF OBJECT_ID(N'dbo.Pedidos', N'U') IS NOT NULL
   AND COL_LENGTH(N'dbo.Pedidos', N'Personas') IS NULL
    ALTER TABLE dbo.Pedidos ADD Personas INT NULL;
GO

EXEC(N'
    IF OBJECT_ID(N''dbo.Pedidos'', N''U'') IS NOT NULL
       AND COL_LENGTH(N''dbo.Pedidos'', N''Personas'') IS NOT NULL
       AND NOT EXISTS (
            SELECT 1 FROM sys.check_constraints
            WHERE name = N''CK_Pedidos_Personas''
              AND parent_object_id = OBJECT_ID(N''dbo.Pedidos''))
        ALTER TABLE dbo.Pedidos WITH CHECK
        ADD CONSTRAINT CK_Pedidos_Personas
            CHECK (Personas IS NULL OR (Personas >= 1 AND Personas <= 100));

    IF OBJECT_ID(N''dbo.Pedidos'', N''U'') IS NOT NULL
       AND COL_LENGTH(N''dbo.Pedidos'', N''Personas'') IS NOT NULL
       AND NOT EXISTS (
            SELECT 1 FROM sys.check_constraints
            WHERE name = N''CK_Pedidos_PersonasPorTipo''
              AND parent_object_id = OBJECT_ID(N''dbo.Pedidos''))
        ALTER TABLE dbo.Pedidos WITH CHECK
        ADD CONSTRAINT CK_Pedidos_PersonasPorTipo
            CHECK ((Tipo = N''ParaLlevar'' AND Personas IS NULL) OR (Tipo = N''Local''));
');

-- Tabla dbo.HistoriaRestaurante. Una sola fila (Id = 1).
-- Sin IDENTITY, sin Activo, sin ROWVERSION, sin índices extra.
-- No altera Usuarios: solo agrega la FK nueva hacia Usuarios(Id).
-- Semilla condicional: INSERT si no existe Id = 1. UPDATE solo si sigue placeholder (ver apply-historia-semilla.sql).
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
GO

IF OBJECT_ID(N'dbo.HistoriaRestaurante', N'U') IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM dbo.HistoriaRestaurante WHERE Id = 1)
BEGIN
    INSERT INTO dbo.HistoriaRestaurante (Id, Titulo, Texto, ActualizadoUtc, ActualizadoPorUsuarioId)
    VALUES (
        1,
        N'Patio El Olvidado — Tradición cordobesa',
        N'# Nuestros orígenes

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

Reservá tu mesa, hacé tu pedido desde la carta digital o pasá sin avisar: en Patio El Olvidado siempre hay un lugar para quien quiere comer bien y sentirse en casa.',
        NULL,
        NULL);
END
GO

-- Actualiza filas que quedaron con el placeholder inicial (deploy sin volver a insertar).
IF OBJECT_ID(N'dbo.HistoriaRestaurante', N'U') IS NOT NULL
BEGIN
    UPDATE dbo.HistoriaRestaurante
    SET Titulo = N'Patio El Olvidado — Tradición cordobesa',
        Texto = N'# Nuestros orígenes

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

Reservá tu mesa, hacé tu pedido desde la carta digital o pasá sin avisar: en Patio El Olvidado siempre hay un lugar para quien quiere comer bien y sentirse en casa.',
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
GO

-- =========================
-- Datos de presentacion
-- Cuentas: admin@patioelolvidado.local / Admin123!
--          empleado@patioelolvidado.local / Empleado123!
--          cliente@patioelolvidado.local / Cliente123!
-- Idempotente por Email / Nombre / Numero. No pisa filas ya cargadas.
-- =========================

IF NOT EXISTS (SELECT 1 FROM Usuarios WHERE Email = N'admin@patioelolvidado.local')
    INSERT INTO Usuarios (Nombre, Email, PasswordHash, AuthProvider, RolId, Estado)
    SELECT N'Administrador Dev', N'admin@patioelolvidado.local',
           N'$2a$11$S/74I45OdtxEL/1EOvTfqOnnPdReXrYoVTmx8NqObz4FXOdfok51.',
           N'Local', r.Id, N'Activo'
    FROM Roles r WHERE r.Nombre = N'Admin';

IF NOT EXISTS (SELECT 1 FROM Usuarios WHERE Email = N'empleado@patioelolvidado.local')
    INSERT INTO Usuarios (Nombre, Email, PasswordHash, AuthProvider, RolId, Estado)
    SELECT N'Empleado Dev', N'empleado@patioelolvidado.local',
           N'$2a$11$NsfFDYBitnuFAV5AfGuA8eUniidBv1u0T42fSKG8xXhDl6My4cE3e',
           N'Local', r.Id, N'Activo'
    FROM Roles r WHERE r.Nombre = N'Empleado';

IF NOT EXISTS (SELECT 1 FROM Usuarios WHERE Email = N'cliente@patioelolvidado.local')
    INSERT INTO Usuarios (Nombre, Email, PasswordHash, AuthProvider, RolId, Estado)
    SELECT N'Cliente Dev', N'cliente@patioelolvidado.local',
           N'$2a$11$c3nBaAgUBtLMn3/M3y3dcekv6inbEVucEJCH4Ph3NpaI.Jjxtd1ja',
           N'Local', r.Id, N'Activo'
    FROM Roles r WHERE r.Nombre = N'Cliente';

IF NOT EXISTS (SELECT 1 FROM Clientes WHERE Email = N'cliente@patioelolvidado.local')
    INSERT INTO Clientes (Nombre, Telefono, Email, Visitas, UsuarioId, Activo)
    SELECT N'Cliente Dev', N'1111111111', N'cliente@patioelolvidado.local', 5, u.Id, 1
    FROM Usuarios u WHERE u.Email = N'cliente@patioelolvidado.local';

IF NOT EXISTS (SELECT 1 FROM Clientes WHERE Nombre = N'Walk-in Mostrador' AND Telefono = N'2222222222')
    INSERT INTO Clientes (Nombre, Telefono, Email, Visitas, UsuarioId, Activo)
    VALUES (N'Walk-in Mostrador', N'2222222222', NULL, 4, NULL, 1);

IF NOT EXISTS (SELECT 1 FROM Clientes WHERE Email = N'ana.benitez@mail.local')
    INSERT INTO Clientes (Nombre, Telefono, Email, Visitas, UsuarioId, Activo)
    VALUES (N'Ana Benitez', N'3415552001', N'ana.benitez@mail.local', 3, NULL, 1);

IF NOT EXISTS (SELECT 1 FROM Clientes WHERE Email = N'pedro.sosa@mail.local')
    INSERT INTO Clientes (Nombre, Telefono, Email, Visitas, UsuarioId, Activo)
    VALUES (N'Pedro Sosa', N'3415552002', N'pedro.sosa@mail.local', 2, NULL, 1);

IF NOT EXISTS (SELECT 1 FROM Clientes WHERE Email = N'familia.ruiz@mail.local')
    INSERT INTO Clientes (Nombre, Telefono, Email, Visitas, UsuarioId, Activo)
    VALUES (N'Familia Ruiz', N'3415552003', N'familia.ruiz@mail.local', 1, NULL, 1);

IF NOT EXISTS (SELECT 1 FROM Empleados WHERE Nombre = N'Empleado Dev')
    INSERT INTO Empleados (Nombre, PuestoId, Telefono, TarifaHora, HorasTrabajadas, UsuarioId, Activo)
    SELECT N'Empleado Dev', p.Id, N'3333333333', 2500.00, 16.0000, u.Id, 1
    FROM Puestos p
    INNER JOIN Usuarios u ON u.Email = N'empleado@patioelolvidado.local'
    WHERE p.Nombre = N'Mozo';

IF NOT EXISTS (SELECT 1 FROM Empleados WHERE Nombre = N'Lucia Fernandez')
    INSERT INTO Empleados (Nombre, PuestoId, Telefono, TarifaHora, HorasTrabajadas, UsuarioId, Activo)
    SELECT N'Lucia Fernandez', p.Id, N'3415553001', 2800.00, 24.0000, NULL, 1
    FROM Puestos p WHERE p.Nombre = N'Moza';

IF NOT EXISTS (SELECT 1 FROM Empleados WHERE Nombre = N'Martin Gomez')
    INSERT INTO Empleados (Nombre, PuestoId, Telefono, TarifaHora, HorasTrabajadas, UsuarioId, Activo)
    SELECT N'Martin Gomez', p.Id, N'3415553002', 3200.00, 32.0000, NULL, 1
    FROM Puestos p WHERE p.Nombre = N'Cocinero';

IF NOT EXISTS (SELECT 1 FROM Empleados WHERE Nombre = N'Sofia Alvarez')
    INSERT INTO Empleados (Nombre, PuestoId, Telefono, TarifaHora, HorasTrabajadas, UsuarioId, Activo)
    SELECT N'Sofia Alvarez', p.Id, N'3415553003', 3100.00, 20.0000, NULL, 1
    FROM Puestos p WHERE p.Nombre = N'Cocinera';

IF NOT EXISTS (SELECT 1 FROM Empleados WHERE Nombre = N'Nicolas Herrera')
    INSERT INTO Empleados (Nombre, PuestoId, Telefono, TarifaHora, HorasTrabajadas, UsuarioId, Activo)
    SELECT N'Nicolas Herrera', p.Id, N'3415553004', 4000.00, 40.0000, NULL, 1
    FROM Puestos p WHERE p.Nombre = N'Encargado';

IF NOT EXISTS (SELECT 1 FROM Empleados WHERE Nombre = N'Valentina Lopez')
    INSERT INTO Empleados (Nombre, PuestoId, Telefono, TarifaHora, HorasTrabajadas, UsuarioId, Activo)
    SELECT N'Valentina Lopez', p.Id, N'3415553005', 2800.00, 18.0000, NULL, 1
    FROM Puestos p WHERE p.Nombre = N'Moza';

IF NOT EXISTS (SELECT 1 FROM Empleados WHERE Nombre = N'Julieta Romero')
    INSERT INTO Empleados (Nombre, PuestoId, Telefono, TarifaHora, HorasTrabajadas, UsuarioId, Activo)
    SELECT N'Julieta Romero', p.Id, N'3415553006', 3000.00, 12.0000, NULL, 1
    FROM Puestos p WHERE p.Nombre = N'Pastelera';

INSERT INTO Mesas (Numero, Capacidad, AmbienteId)
SELECT v.Numero, v.Capacidad, a.Id
FROM (VALUES (5, 2), (6, 4), (7, 4), (8, 6)) AS v(Numero, Capacidad)
INNER JOIN Ambientes a ON a.Nombre = N'Ambiente 2'
WHERE NOT EXISTS (SELECT 1 FROM Mesas m WHERE m.Numero = v.Numero);

INSERT INTO Productos (Nombre, Descripcion, Precio, Categoria, Imagen, Etiquetas, Activo)
SELECT v.Nombre, v.Descripcion, v.Precio, v.Categoria, v.Imagen, v.Etiquetas, 1
FROM (VALUES
    (N'Empanada de carne', N'Empanada criolla al horno', 2200.00, N'Entradas', N'/fotos/menu/empanadas.jpg', N'clasico,horno'),
    (N'Milanesa napolitana', N'Con papas fritas', 9800.00, N'Platos', N'/fotos/menu/mila-napo.jpg', N'clasico'),
    (N'Limonada', N'Natural con menta', 3500.00, N'Bebidas', N'/fotos/menu/limonada.jpg', N'fresco,sin alcohol'),
    (N'Provoleta', N'A la parrilla con oregano', 5200.00, N'Entradas', N'/fotos/menu/provoleta.jpg', N'parrilla,vegetariano'),
    (N'Tabla de quesos', N'Quesos y fiambres para compartir', 8200.00, N'Entradas', N'/fotos/menu/picada.jpg', N'compartir'),
    (N'Bife de chorizo', N'Con guarnicion a eleccion', 15800.00, N'Platos', N'/fotos/menu/bife-chorizo.jpg', N'parrilla'),
    (N'Noquis con tuco', N'Pasta casera con salsa de tomate', 8900.00, N'Platos', N'/fotos/menu/noquis.jpg', N'pasta'),
    (N'Ensalada mixta', N'Lechuga, tomate y cebolla', 6200.00, N'Platos', N'/fotos/menu/ensalada-mixta.jpg', N'fresco,vegetariano'),
    (N'Flan casero', N'Con dulce de leche y crema', 3600.00, N'Postres', N'/fotos/menu/flan-casero.jpg', N'dulce'),
    (N'Cafe', N'Espresso', 2200.00, N'Bebidas', N'/fotos/menu/cafe.jpg', N'caliente'),
    (N'Fernet con cola', N'Vaso largo', 5200.00, N'Bebidas', N'/fotos/menu/jarra-fernet.webp', N'alcohol'),
    (N'Cerveza rubia', N'Lata 473 ml', 4000.00, N'Bebidas', N'/fotos/menu/lata-brahma.jpg', N'alcohol'),
    (N'Milanesa a caballo', N'Con papas fritas y huevo frito', 10800.00, N'Platos', N'/fotos/menu/mila-caballo.jpg', N'clasico'),
    (N'Milanesa con pure', N'Con pure casero', 10200.00, N'Platos', N'/fotos/menu/mila-pure.jpg', N'clasico'),
    (N'Asado', N'Parrilla de cortes varios', 17200.00, N'Platos', N'/fotos/menu/asado.jpg', N'parrilla,compartir'),
    (N'Locro', N'Locro tradicional', 9800.00, N'Platos', N'/fotos/menu/locro.jpg', N'clasico'),
    (N'Hamburguesa', N'Hamburguesa completa', 8200.00, N'Platos', N'/fotos/menu/hamburguesa.jpg', N'clasico'),
    (N'Pizza muzzarella', N'Pizza a la piedra', 10800.00, N'Platos', N'/fotos/menu/pizza.jpg', N'clasico'),
    (N'Pizza re loca', N'Especial de la casa', 11200.00, N'Platos', N'/fotos/menu/pizza-re-loca.jpg', N'clasico'),
    (N'Pizza re loca 2 sabores', N'Dos gustos a eleccion', 12800.00, N'Platos', N'/fotos/menu/pizza-re-loca-2.jpg', N'clasico'),
    (N'Pizza re loca 4 sabores', N'Cuatro gustos a eleccion', 14800.00, N'Platos', N'/fotos/menu/pizza-re-loca-4.jpg', N'clasico'),
    (N'Sandwich de milanesa', N'En pan francés', 6800.00, N'Platos', N'/fotos/menu/sandwich-milanesa.jpg', N'clasico'),
    (N'Sandwich de lomo', N'Con tomate y lechuga', 8500.00, N'Platos', N'/fotos/menu/sandwich-lomo.jpg', N'clasico'),
    (N'Budin de pan', N'Casero con dulce', 3200.00, N'Postres', N'/fotos/menu/budin-pan.jpg', N'dulce'),
    (N'Helado', N'Porcion de helado', 4000.00, N'Postres', N'/fotos/menu/helado.jpg', N'dulce'),
    (N'Jarra Gancia', N'Jarra para compartir', 8500.00, N'Bebidas', N'/fotos/menu/jarra-gancia.jpg', N'alcohol'),
    (N'Jarra Sky', N'Jarra para compartir', 8500.00, N'Bebidas', N'/fotos/menu/jarra-sky.jpg', N'alcohol'),
    (N'Brahma', N'Cerveza rubia 1 L', 4800.00, N'Bebidas', N'/fotos/menu/brahma.jpg', N'alcohol'),
    (N'Cerveza Santa Fe', N'Lata o botella', 4200.00, N'Bebidas', N'/fotos/menu/santa-fe.jpg', N'alcohol'),
    (N'Sangria', N'Copa de sangria', 5800.00, N'Bebidas', N'/fotos/menu/sangria.jpg', N'alcohol'),
    (N'Whisky', N'Vaso', 6800.00, N'Bebidas', N'/fotos/menu/whisky.jpg', N'alcohol'),
    (N'Soda', N'Sifon o botella', 2400.00, N'Bebidas', N'/fotos/menu/soda.jpg', N'sin alcohol'),
    (N'Agua mineral 500 ml', N'Botella', 1800.00, N'Bebidas', N'/fotos/menu/agua-500.jpg', N'sin alcohol'),
    (N'Agua mineral 1,5 L', N'Botella', 2600.00, N'Bebidas', N'/fotos/menu/agua-1-5l.jpg', N'sin alcohol'),
    (N'Aquarius limonada 1,5 L', N'Gaseosa sabor limonada', 3400.00, N'Bebidas', N'/fotos/menu/aquarius-limonada.jpg', N'sin alcohol'),
    (N'Aquarius manzana 1,5 L', N'Gaseosa sabor manzana', 3400.00, N'Bebidas', N'/fotos/menu/aquarius-manzana.jpg', N'sin alcohol'),
    (N'Aquarius naranja 1,5 L', N'Gaseosa sabor naranja', 3400.00, N'Bebidas', N'/fotos/menu/aquarius-naranja.jpg', N'sin alcohol'),
    (N'Aquarius pera 1,5 L', N'Gaseosa sabor pera', 3400.00, N'Bebidas', N'/fotos/menu/aquarius-pera.jpg', N'sin alcohol'),
    (N'Aquarius pomelo 1,5 L', N'Gaseosa sabor pomelo', 3400.00, N'Bebidas', N'/fotos/menu/aquarius-pomelo.jpg', N'sin alcohol'),
    (N'Aquarius uva 1,5 L', N'Gaseosa sabor uva', 3400.00, N'Bebidas', N'/fotos/menu/aquarius-uva.jpg', N'sin alcohol'),
    (N'Coca-Cola 1,25 L', N'Gaseosa', 3600.00, N'Bebidas', N'/fotos/menu/coca-1-25.jpg', N'sin alcohol'),
    (N'Coca-Cola 1,5 L', N'Gaseosa', 4000.00, N'Bebidas', N'/fotos/menu/coca-1-5.jpg', N'sin alcohol'),
    (N'Coca-Cola Zero 1,5 L', N'Gaseosa sin azucar', 4000.00, N'Bebidas', N'/fotos/menu/coca-zero-1-5.jpg', N'sin alcohol'),
    (N'Fanta 1,25 L', N'Gaseosa sabor naranja', 3600.00, N'Bebidas', N'/fotos/menu/fanta-1-25.webp', N'sin alcohol'),
    (N'Sprite 1,25 L', N'Gaseosa lima-limon', 3600.00, N'Bebidas', N'/fotos/menu/sprite-1-25.webp', N'sin alcohol'),
    (N'Sprite 1,5 L', N'Gaseosa lima-limon', 4000.00, N'Bebidas', N'/fotos/menu/sprite-1-5.jpg', N'sin alcohol'),
    (N'Vino Estancia Mendoza 750 ml', N'Tinto', 10800.00, N'Bebidas', N'/fotos/menu/vino-estancia-mendoza.jpg', N'alcohol'),
    (N'Vino Estate Malbec 750 ml', N'Malbec', 11800.00, N'Bebidas', N'/fotos/menu/vino-estate-malbec.jpg', N'alcohol'),
    (N'Vino Rutini Malbec 750 ml', N'Malbec premium', 15200.00, N'Bebidas', N'/fotos/menu/vino-rutini-malbec.jpg', N'alcohol'),
    (N'Vino dulce Alma Mora', N'Tinto dulce', 9200.00, N'Bebidas', N'/fotos/menu/vino-alma-mora.jpg', N'alcohol'),
    (N'Vino dulce Santa Julia', N'Tinto dulce', 8800.00, N'Bebidas', N'/fotos/menu/vino-santa-julia.jpg', N'alcohol'),
    (N'Espumante Estancia Mendoza', N'Brut', 10200.00, N'Bebidas', N'/fotos/menu/espumante-estancia-mendoza.jpg', N'alcohol')
) AS v(Nombre, Descripcion, Precio, Categoria, Imagen, Etiquetas)
WHERE NOT EXISTS (SELECT 1 FROM Productos p WHERE p.Nombre = v.Nombre);

SET QUOTED_IDENTIFIER ON;

UPDATE p
SET p.Imagen = v.Imagen
FROM Productos p
INNER JOIN (VALUES
    (N'Empanada de carne', N'/fotos/menu/empanadas.jpg'),
    (N'Milanesa napolitana', N'/fotos/menu/mila-napo.jpg'),
    (N'Limonada', N'/fotos/menu/limonada.jpg'),
    (N'Provoleta', N'/fotos/menu/provoleta.jpg'),
    (N'Tabla de quesos', N'/fotos/menu/picada.jpg'),
    (N'Bife de chorizo', N'/fotos/menu/bife-chorizo.jpg'),
    (N'Noquis con tuco', N'/fotos/menu/noquis.jpg'),
    (N'Ensalada mixta', N'/fotos/menu/ensalada-mixta.jpg'),
    (N'Flan casero', N'/fotos/menu/flan-casero.jpg'),
    (N'Cafe', N'/fotos/menu/cafe.jpg'),
    (N'Fernet con cola', N'/fotos/menu/jarra-fernet.webp'),
    (N'Cerveza rubia', N'/fotos/menu/lata-brahma.jpg'),
    (N'Milanesa a caballo', N'/fotos/menu/mila-caballo.jpg'),
    (N'Milanesa con pure', N'/fotos/menu/mila-pure.jpg'),
    (N'Asado', N'/fotos/menu/asado.jpg'),
    (N'Locro', N'/fotos/menu/locro.jpg'),
    (N'Hamburguesa', N'/fotos/menu/hamburguesa.jpg'),
    (N'Pizza muzzarella', N'/fotos/menu/pizza.jpg'),
    (N'Pizza re loca', N'/fotos/menu/pizza-re-loca.jpg'),
    (N'Pizza re loca 2 sabores', N'/fotos/menu/pizza-re-loca-2.jpg'),
    (N'Pizza re loca 4 sabores', N'/fotos/menu/pizza-re-loca-4.jpg'),
    (N'Sandwich de milanesa', N'/fotos/menu/sandwich-milanesa.jpg'),
    (N'Sandwich de lomo', N'/fotos/menu/sandwich-lomo.jpg'),
    (N'Budin de pan', N'/fotos/menu/budin-pan.jpg'),
    (N'Helado', N'/fotos/menu/helado.jpg'),
    (N'Jarra Gancia', N'/fotos/menu/jarra-gancia.jpg'),
    (N'Jarra Sky', N'/fotos/menu/jarra-sky.jpg'),
    (N'Brahma', N'/fotos/menu/brahma.jpg'),
    (N'Cerveza Santa Fe', N'/fotos/menu/santa-fe.jpg'),
    (N'Sangria', N'/fotos/menu/sangria.jpg'),
    (N'Whisky', N'/fotos/menu/whisky.jpg'),
    (N'Soda', N'/fotos/menu/soda.jpg'),
    (N'Agua mineral 500 ml', N'/fotos/menu/agua-500.jpg'),
    (N'Agua mineral 1,5 L', N'/fotos/menu/agua-1-5l.jpg'),
    (N'Aquarius limonada 1,5 L', N'/fotos/menu/aquarius-limonada.jpg'),
    (N'Aquarius manzana 1,5 L', N'/fotos/menu/aquarius-manzana.jpg'),
    (N'Aquarius naranja 1,5 L', N'/fotos/menu/aquarius-naranja.jpg'),
    (N'Aquarius pera 1,5 L', N'/fotos/menu/aquarius-pera.jpg'),
    (N'Aquarius pomelo 1,5 L', N'/fotos/menu/aquarius-pomelo.jpg'),
    (N'Aquarius uva 1,5 L', N'/fotos/menu/aquarius-uva.jpg'),
    (N'Coca-Cola 1,25 L', N'/fotos/menu/coca-1-25.jpg'),
    (N'Coca-Cola 1,5 L', N'/fotos/menu/coca-1-5.jpg'),
    (N'Coca-Cola Zero 1,5 L', N'/fotos/menu/coca-zero-1-5.jpg'),
    (N'Fanta 1,25 L', N'/fotos/menu/fanta-1-25.webp'),
    (N'Sprite 1,25 L', N'/fotos/menu/sprite-1-25.webp'),
    (N'Sprite 1,5 L', N'/fotos/menu/sprite-1-5.jpg'),
    (N'Vino Estancia Mendoza 750 ml', N'/fotos/menu/vino-estancia-mendoza.jpg'),
    (N'Vino Estate Malbec 750 ml', N'/fotos/menu/vino-estate-malbec.jpg'),
    (N'Vino Rutini Malbec 750 ml', N'/fotos/menu/vino-rutini-malbec.jpg'),
    (N'Vino dulce Alma Mora', N'/fotos/menu/vino-alma-mora.jpg'),
    (N'Vino dulce Santa Julia', N'/fotos/menu/vino-santa-julia.jpg'),
    (N'Espumante Estancia Mendoza', N'/fotos/menu/espumante-estancia-mendoza.jpg')
) AS v(Nombre, Imagen) ON p.Nombre = v.Nombre
WHERE p.Activo = 1
  AND p.Nombre NOT LIKE N'TESTER-%'
  AND (p.Imagen IS NULL OR p.Imagen NOT LIKE N'/fotos/menu/%');

INSERT INTO Promociones (Nombre, Descripcion, Tipo, ComprasCada, VigenteDesde, VigenteHasta, Activo, Alcance)
SELECT v.Nombre, v.Descripcion, v.Tipo, v.ComprasCada, '2026-01-01', '2028-12-31', 1, v.Alcance
FROM (VALUES
    (N'Cada 5 compras: comida', N'Se activa cada 5 pedidos cobrados, en el salon o para llevar. No cambia el total del pedido.', N'Comida', 5, N'Cliente'),
    (N'Por cada compra', N'Te corresponde cada vez que el local te cobra un pedido, en el salon o para llevar. El precio del pedido sigue igual.', N'Bebida', 1, N'Cliente'),
    (N'Cada 3 compras: picada', N'Se activa cada 3 pedidos cobrados, en el salon o para llevar. No cambia el total del pedido.', N'Picada', 3, N'Cliente'),
    (N'Cortesia de la casa', N'El local la ofrece a cualquier cliente, sea tu primera visita o ya hayas comprado. Queda anotada en el pedido y el precio sigue igual.', N'Comida y bebida', 1, N'General'),
    (N'Menu de la casa', N'Tambien es para cualquier cliente. La ves aunque todavia no te corresponda una por cantidad de compras. El precio del pedido sigue igual.', N'Comida', 1, N'General')
) AS v(Nombre, Descripcion, Tipo, ComprasCada, Alcance)
WHERE NOT EXISTS (SELECT 1 FROM Promociones p WHERE p.Nombre = v.Nombre);

INSERT INTO PromocionProductos (PromocionId, ProductoId)
SELECT pr.Id, p.Id
FROM (VALUES
    (N'Cada 5 compras: comida', N'Milanesa napolitana'),
    (N'Cada 5 compras: comida', N'Bife de chorizo'),
    (N'Cada 5 compras: comida', N'Noquis con tuco'),
    (N'Por cada compra', N'Limonada'),
    (N'Por cada compra', N'Cafe'),
    (N'Por cada compra', N'Cerveza rubia'),
    (N'Cada 3 compras: picada', N'Provoleta'),
    (N'Cada 3 compras: picada', N'Tabla de quesos'),
    (N'Cortesia de la casa', N'Empanada de carne'),
    (N'Cortesia de la casa', N'Fernet con cola'),
    (N'Menu de la casa', N'Milanesa napolitana'),
    (N'Menu de la casa', N'Limonada')
) AS v(Promocion, Producto)
INNER JOIN Promociones pr ON pr.Nombre = v.Promocion
INNER JOIN Productos p ON p.Nombre = v.Producto
WHERE NOT EXISTS (
    SELECT 1 FROM PromocionProductos pp
    WHERE pp.PromocionId = pr.Id AND pp.ProductoId = p.Id);

INSERT INTO Proveedores (Nombre, Contacto, Telefono, Email, Activo)
SELECT v.Nombre, v.Contacto, v.Telefono, v.Email, 1
FROM (VALUES
    (N'Distribuidora del Litoral', N'Juan Perez', N'3415551001', N'pedidos@litoral.local'),
    (N'Bebidas Rosario SA', N'Maria Lopez', N'3415551002', N'ventas@bebidasrosario.local'),
    (N'Almacen Central', N'Carlos Diaz', N'3415551003', N'almacen@central.local'),
    (N'Descartables del Patio', N'Ana Ruiz', N'3415551004', N'descartables@patio.local')
) AS v(Nombre, Contacto, Telefono, Email)
WHERE NOT EXISTS (SELECT 1 FROM Proveedores p WHERE p.Nombre = v.Nombre);

INSERT INTO StockItems (Nombre, Descripcion, Unidad, CantidadActual, StockMinimo, Activo, ProveedorId, PrecioCompra)
SELECT v.Nombre, v.Descripcion, v.Unidad, v.CantidadActual, v.StockMinimo, 1, pr.Id, v.PrecioCompra
FROM (VALUES
    (N'Fernet', N'Botella 750 ml', N'Botella', 12.000, 6.000, N'Bebidas Rosario SA', 8500.00),
    (N'Gancia', N'Aperitivo', N'Botella', 8.000, 4.000, N'Bebidas Rosario SA', 6200.00),
    (N'Vodka', N'Botella 700 ml', N'Botella', 7.000, 3.000, N'Bebidas Rosario SA', 7800.00),
    (N'Gin', N'Botella 700 ml', N'Botella', 6.000, 3.000, N'Bebidas Rosario SA', 9100.00),
    (N'Ron', N'Botella 700 ml', N'Botella', 5.000, 3.000, N'Bebidas Rosario SA', 7400.00),
    (N'Cerveza rubia', N'Lata 473 ml', N'Lata', 60.000, 24.000, N'Bebidas Rosario SA', 900.00),
    (N'Cerveza IPA', N'Botella 500 ml', N'Botella', 24.000, 12.000, N'Bebidas Rosario SA', 1400.00),
    (N'Cerveza barril', N'Barril 50 L', N'Barril', 3.000, 1.000, N'Bebidas Rosario SA', 85000.00),
    (N'Vino tinto', N'Botella 750 ml', N'Botella', 10.000, 6.000, N'Bebidas Rosario SA', 4500.00),
    (N'Vino blanco', N'Botella 750 ml', N'Botella', 7.000, 4.000, N'Bebidas Rosario SA', 4200.00),
    (N'Gaseosa cola', N'Lata 354 ml', N'Lata', 48.000, 24.000, N'Bebidas Rosario SA', 700.00),
    (N'Gaseosa lima limon', N'Lata 354 ml', N'Lata', 36.000, 18.000, N'Bebidas Rosario SA', 700.00),
    (N'Agua mineral', N'Botella 500 ml', N'Botella', 26.000, 12.000, N'Bebidas Rosario SA', 500.00),
    (N'Agua con gas', N'Botella 500 ml', N'Botella', 22.000, 12.000, N'Bebidas Rosario SA', 550.00),
    (N'Jugo de naranja', N'Bidon', N'L', 8.000, 4.000, N'Almacen Central', 1800.00),
    (N'Jarabe de goma', N'Para cocteles', N'ml', 1000.000, 300.000, N'Almacen Central', 2.50),
    (N'Hielo', N'Bolsa', N'Kg', 10.000, 8.000, N'Distribuidora del Litoral', 400.00),
    (N'Limon', N'Para limonada y cocteles', N'Kg', 4.000, 3.000, N'Distribuidora del Litoral', 1800.00),
    (N'Azucar', N'Blanca', N'g', 2500.000, 500.000, N'Almacen Central', 1.20),
    (N'Aceitunas', N'Verdes', N'g', 1000.000, 400.000, N'Almacen Central', 4.50),
    (N'Mani', N'Salado', N'g', 1500.000, 500.000, N'Almacen Central', 3.80),
    (N'Energetica', N'Lata 473 ml', N'Lata', 24.000, 12.000, N'Bebidas Rosario SA', 1600.00),
    (N'Servilletas', N'Caja de salon', N'Caja', 6.000, 2.000, N'Descartables del Patio', 2200.00),
    (N'Vasos descartables', N'Pack', N'Docena', 10.000, 5.000, N'Descartables del Patio', 900.00),
    (N'Sorbetes', N'Pack', N'Unidad', 170.000, 50.000, N'Descartables del Patio', 15.00),
    (N'Carne picada', N'Para empanadas', N'Kg', 8.000, 3.000, N'Distribuidora del Litoral', 6200.00),
    (N'Tapa de nalga', N'Para milanesas', N'Kg', 10.000, 4.000, N'Distribuidora del Litoral', 7800.00),
    (N'Pan rallado', N'Rebozado', N'Kg', 5.000, 2.000, N'Almacen Central', 1500.00),
    (N'Huevos', N'Maple', N'Docena', 10.000, 4.000, N'Almacen Central', 2800.00),
    (N'Papa', N'Para fritas', N'Kg', 20.000, 8.000, N'Distribuidora del Litoral', 900.00),
    (N'Harina', N'000', N'Kg', 12.000, 5.000, N'Almacen Central', 1100.00),
    (N'Aceite', N'Girasol', N'L', 60.000, 4.000, N'Almacen Central', 2400.00),
    (N'Queso mozzarella', N'Para napolitana', N'Kg', 6.000, 2.000, N'Distribuidora del Litoral', 7200.00),
    (N'Jamon cocido', N'Feteado', N'Kg', 3.000, 1.000, N'Distribuidora del Litoral', 8900.00),
    (N'Tomate', N'Perita', N'Kg', 8.000, 3.000, N'Distribuidora del Litoral', 1600.00),
    (N'Menta', N'Para limonada', N'Kg', 1.000, 0.300, N'Distribuidora del Litoral', 3500.00),
    (N'Cafe molido', N'Tueste medio', N'Kg', 3.000, 1.000, N'Almacen Central', 9800.00),
    (N'Leche', N'Entera', N'L', 12.000, 6.000, N'Almacen Central', 1400.00),
    (N'Yerba', N'Con palo', N'Kg', 5.000, 2.000, N'Almacen Central', 3200.00)
) AS v(Nombre, Descripcion, Unidad, CantidadActual, StockMinimo, Proveedor, PrecioCompra)
LEFT JOIN Proveedores pr ON pr.Nombre = v.Proveedor
WHERE NOT EXISTS (SELECT 1 FROM StockItems s WHERE s.Nombre = v.Nombre);

SET QUOTED_IDENTIFIER ON;

UPDATE s
SET s.ProveedorId = pr.Id,
    s.PrecioCompra = COALESCE(s.PrecioCompra, v.PrecioCompra)
FROM StockItems s
INNER JOIN (VALUES
    (N'Fernet', N'Bebidas Rosario SA', 8500.00),
    (N'Gancia', N'Bebidas Rosario SA', 6200.00),
    (N'Vodka', N'Bebidas Rosario SA', 7800.00),
    (N'Gin', N'Bebidas Rosario SA', 9100.00),
    (N'Ron', N'Bebidas Rosario SA', 7400.00),
    (N'Cerveza rubia', N'Bebidas Rosario SA', 900.00),
    (N'Cerveza IPA', N'Bebidas Rosario SA', 1400.00),
    (N'Cerveza barril', N'Bebidas Rosario SA', 85000.00),
    (N'Vino tinto', N'Bebidas Rosario SA', 4500.00),
    (N'Vino blanco', N'Bebidas Rosario SA', 4200.00),
    (N'Gaseosa cola', N'Bebidas Rosario SA', 700.00),
    (N'Gaseosa lima limon', N'Bebidas Rosario SA', 700.00),
    (N'Agua mineral', N'Bebidas Rosario SA', 500.00),
    (N'Agua con gas', N'Bebidas Rosario SA', 550.00),
    (N'Jugo de naranja', N'Almacen Central', 1800.00),
    (N'Jarabe de goma', N'Almacen Central', 2.50),
    (N'Hielo', N'Distribuidora del Litoral', 400.00),
    (N'Limon', N'Distribuidora del Litoral', 1800.00),
    (N'Azucar', N'Almacen Central', 1.20),
    (N'Aceitunas', N'Almacen Central', 4.50),
    (N'Mani', N'Almacen Central', 3.80),
    (N'Energetica', N'Bebidas Rosario SA', 1600.00),
    (N'Servilletas', N'Descartables del Patio', 2200.00),
    (N'Vasos descartables', N'Descartables del Patio', 900.00),
    (N'Sorbetes', N'Descartables del Patio', 15.00),
    (N'Carne picada', N'Distribuidora del Litoral', 6200.00),
    (N'Tapa de nalga', N'Distribuidora del Litoral', 7800.00),
    (N'Pan rallado', N'Almacen Central', 1500.00),
    (N'Huevos', N'Almacen Central', 2800.00),
    (N'Papa', N'Distribuidora del Litoral', 900.00),
    (N'Harina', N'Almacen Central', 1100.00),
    (N'Aceite', N'Almacen Central', 2400.00),
    (N'Queso mozzarella', N'Distribuidora del Litoral', 7200.00),
    (N'Jamon cocido', N'Distribuidora del Litoral', 8900.00),
    (N'Tomate', N'Distribuidora del Litoral', 1600.00),
    (N'Menta', N'Distribuidora del Litoral', 3500.00),
    (N'Cafe molido', N'Almacen Central', 9800.00),
    (N'Leche', N'Almacen Central', 1400.00),
    (N'Yerba', N'Almacen Central', 3200.00)
) AS v(Nombre, Proveedor, PrecioCompra) ON s.Nombre = v.Nombre
INNER JOIN Proveedores pr ON pr.Nombre = v.Proveedor AND pr.Activo = 1
WHERE s.Nombre NOT LIKE N'TESTER-%'
  AND s.ProveedorId IS NULL;

INSERT INTO StockItems (Nombre, Descripcion, Unidad, CantidadActual, StockMinimo, Activo, ProveedorId, PrecioCompra)
SELECT v.Nombre, v.Descripcion, v.Unidad, v.CantidadActual, v.StockMinimo, 1, pr.Id, v.PrecioCompra
FROM (VALUES
    (N'Empanada de carne', N'Porciones para el menu', N'Unidad', 40.000, 12.000, N'Distribuidora del Litoral', 600.00),
    (N'Milanesa napolitana', N'Porciones para el menu', N'Unidad', 20.000, 6.000, N'Distribuidora del Litoral', 4200.00),
    (N'Limonada', N'Insumos de limonada natural', N'L', 10.000, 3.000, N'Distribuidora del Litoral', 900.00),
    (N'Provoleta', N'Hormas para parrilla', N'Unidad', 16.000, 6.000, N'Distribuidora del Litoral', 2200.00),
    (N'Tabla de quesos', N'Picadas armadas', N'Unidad', 10.000, 3.000, N'Distribuidora del Litoral', 3800.00),
    (N'Bife de chorizo', N'Cortes para parrilla', N'Kg', 12.000, 4.000, N'Distribuidora del Litoral', 7800.00),
    (N'Noquis con tuco', N'Porciones para el menu', N'Unidad', 18.000, 6.000, N'Almacen Central', 2800.00),
    (N'Ensalada mixta', N'Porciones para el menu', N'Unidad', 16.000, 5.000, N'Distribuidora del Litoral', 1800.00),
    (N'Flan casero', N'Porciones para el menu', N'Unidad', 20.000, 6.000, N'Almacen Central', 1100.00),
    (N'Cafe', N'Cafe para espresso', N'Kg', 3.000, 1.000, N'Almacen Central', 9800.00),
    (N'Fernet con cola', N'Insumos de barra', N'Unidad', 24.000, 8.000, N'Bebidas Rosario SA', 1800.00),
    (N'Milanesa a caballo', N'Porciones para el menu', N'Unidad', 16.000, 5.000, N'Distribuidora del Litoral', 4500.00),
    (N'Milanesa con pure', N'Porciones para el menu', N'Unidad', 16.000, 5.000, N'Distribuidora del Litoral', 4300.00),
    (N'Asado', N'Porciones de parrilla', N'Kg', 15.000, 5.000, N'Distribuidora del Litoral', 8200.00),
    (N'Locro', N'Porciones para el menu', N'Unidad', 14.000, 4.000, N'Distribuidora del Litoral', 3200.00),
    (N'Hamburguesa', N'Porciones para el menu', N'Unidad', 20.000, 6.000, N'Distribuidora del Litoral', 2800.00),
    (N'Pizza muzzarella', N'Pizzas para el menu', N'Unidad', 12.000, 4.000, N'Distribuidora del Litoral', 4200.00),
    (N'Pizza re loca', N'Pizzas para el menu', N'Unidad', 10.000, 3.000, N'Distribuidora del Litoral', 4500.00),
    (N'Pizza re loca 2 sabores', N'Pizzas para el menu', N'Unidad', 10.000, 3.000, N'Distribuidora del Litoral', 4800.00),
    (N'Pizza re loca 4 sabores', N'Pizzas para el menu', N'Unidad', 8.000, 3.000, N'Distribuidora del Litoral', 5400.00),
    (N'Sandwich de milanesa', N'Porciones para el menu', N'Unidad', 16.000, 5.000, N'Distribuidora del Litoral', 2500.00),
    (N'Sandwich de lomo', N'Porciones para el menu', N'Unidad', 14.000, 4.000, N'Distribuidora del Litoral', 3200.00),
    (N'Budin de pan', N'Porciones para el menu', N'Unidad', 12.000, 4.000, N'Almacen Central', 1000.00),
    (N'Helado', N'Porciones para el menu', N'Unidad', 18.000, 6.000, N'Almacen Central', 1400.00),
    (N'Jarra Gancia', N'Jarras para compartir', N'Unidad', 10.000, 3.000, N'Bebidas Rosario SA', 2800.00),
    (N'Jarra Sky', N'Jarras para compartir', N'Unidad', 10.000, 3.000, N'Bebidas Rosario SA', 2800.00),
    (N'Brahma', N'Cerveza 1 L', N'Botella', 24.000, 8.000, N'Bebidas Rosario SA', 1600.00),
    (N'Cerveza Santa Fe', N'Cerveza rubia', N'Botella', 24.000, 8.000, N'Bebidas Rosario SA', 1500.00),
    (N'Sangria', N'Porciones de barra', N'L', 8.000, 3.000, N'Bebidas Rosario SA', 1800.00),
    (N'Whisky', N'Botella 750 ml', N'Botella', 6.000, 2.000, N'Bebidas Rosario SA', 9800.00),
    (N'Soda', N'Sifon o botella', N'Botella', 18.000, 6.000, N'Bebidas Rosario SA', 700.00),
    (N'Agua mineral 500 ml', N'Botella', N'Botella', 36.000, 12.000, N'Bebidas Rosario SA', 500.00),
    (N'Agua mineral 1,5 L', N'Botella', N'Botella', 24.000, 8.000, N'Bebidas Rosario SA', 800.00),
    (N'Aquarius limonada 1,5 L', N'Gaseosa', N'Botella', 12.000, 4.000, N'Bebidas Rosario SA', 1200.00),
    (N'Aquarius manzana 1,5 L', N'Gaseosa', N'Botella', 12.000, 4.000, N'Bebidas Rosario SA', 1200.00),
    (N'Aquarius naranja 1,5 L', N'Gaseosa', N'Botella', 12.000, 4.000, N'Bebidas Rosario SA', 1200.00),
    (N'Aquarius pera 1,5 L', N'Gaseosa', N'Botella', 12.000, 4.000, N'Bebidas Rosario SA', 1200.00),
    (N'Aquarius pomelo 1,5 L', N'Gaseosa', N'Botella', 12.000, 4.000, N'Bebidas Rosario SA', 1200.00),
    (N'Aquarius uva 1,5 L', N'Gaseosa', N'Botella', 12.000, 4.000, N'Bebidas Rosario SA', 1200.00),
    (N'Coca-Cola 1,25 L', N'Gaseosa', N'Botella', 18.000, 6.000, N'Bebidas Rosario SA', 1400.00),
    (N'Coca-Cola 1,5 L', N'Gaseosa', N'Botella', 18.000, 6.000, N'Bebidas Rosario SA', 1600.00),
    (N'Coca-Cola Zero 1,5 L', N'Gaseosa', N'Botella', 12.000, 4.000, N'Bebidas Rosario SA', 1600.00),
    (N'Fanta 1,25 L', N'Gaseosa', N'Botella', 12.000, 4.000, N'Bebidas Rosario SA', 1400.00),
    (N'Sprite 1,25 L', N'Gaseosa', N'Botella', 12.000, 4.000, N'Bebidas Rosario SA', 1400.00),
    (N'Sprite 1,5 L', N'Gaseosa', N'Botella', 12.000, 4.000, N'Bebidas Rosario SA', 1600.00),
    (N'Vino Estancia Mendoza 750 ml', N'Tinto', N'Botella', 10.000, 4.000, N'Bebidas Rosario SA', 3200.00),
    (N'Vino Estate Malbec 750 ml', N'Malbec', N'Botella', 8.000, 3.000, N'Bebidas Rosario SA', 3800.00),
    (N'Vino Rutini Malbec 750 ml', N'Malbec premium', N'Botella', 6.000, 2.000, N'Bebidas Rosario SA', 5200.00),
    (N'Vino dulce Alma Mora', N'Tinto dulce', N'Botella', 8.000, 3.000, N'Bebidas Rosario SA', 2800.00),
    (N'Vino dulce Santa Julia', N'Tinto dulce', N'Botella', 8.000, 3.000, N'Bebidas Rosario SA', 2600.00),
    (N'Espumante Estancia Mendoza', N'Brut', N'Botella', 8.000, 3.000, N'Bebidas Rosario SA', 3000.00)
) AS v(Nombre, Descripcion, Unidad, CantidadActual, StockMinimo, Proveedor, PrecioCompra)
LEFT JOIN Proveedores pr ON pr.Nombre = v.Proveedor
WHERE NOT EXISTS (SELECT 1 FROM StockItems s WHERE s.Nombre = v.Nombre);

INSERT INTO MovimientosStock (StockItemId, Tipo, Cantidad, Motivo, FechaUtc, RegistradoPorUsuarioId, ProveedorId, PrecioCompra)
SELECT s.Id, N'Entrada', s.CantidadActual, N'Alta inicial', SYSUTCDATETIME(), u.Id, s.ProveedorId, s.PrecioCompra
FROM StockItems s
INNER JOIN Usuarios u ON u.Email = N'admin@patioelolvidado.local'
WHERE s.Nombre IN (
    N'Empanada de carne', N'Milanesa napolitana', N'Limonada', N'Provoleta', N'Tabla de quesos',
    N'Bife de chorizo', N'Noquis con tuco', N'Ensalada mixta', N'Flan casero', N'Cafe',
    N'Fernet con cola', N'Milanesa a caballo', N'Milanesa con pure', N'Asado', N'Locro',
    N'Hamburguesa', N'Pizza muzzarella', N'Pizza re loca', N'Pizza re loca 2 sabores', N'Pizza re loca 4 sabores',
    N'Sandwich de milanesa', N'Sandwich de lomo', N'Budin de pan', N'Helado', N'Jarra Gancia', N'Jarra Sky',
    N'Brahma', N'Cerveza Santa Fe', N'Sangria', N'Whisky', N'Soda', N'Agua mineral 500 ml', N'Agua mineral 1,5 L',
    N'Aquarius limonada 1,5 L', N'Aquarius manzana 1,5 L', N'Aquarius naranja 1,5 L', N'Aquarius pera 1,5 L',
    N'Aquarius pomelo 1,5 L', N'Aquarius uva 1,5 L', N'Coca-Cola 1,25 L', N'Coca-Cola 1,5 L', N'Coca-Cola Zero 1,5 L',
    N'Fanta 1,25 L', N'Sprite 1,25 L', N'Sprite 1,5 L', N'Vino Estancia Mendoza 750 ml', N'Vino Estate Malbec 750 ml',
    N'Vino Rutini Malbec 750 ml', N'Vino dulce Alma Mora', N'Vino dulce Santa Julia', N'Espumante Estancia Mendoza'
)
AND NOT EXISTS (SELECT 1 FROM MovimientosStock m WHERE m.StockItemId = s.Id);

IF NOT EXISTS (SELECT 1 FROM MovimientosStock)
BEGIN
    INSERT INTO MovimientosStock (StockItemId, Tipo, Cantidad, Motivo, FechaUtc, RegistradoPorUsuarioId, ProveedorId, PrecioCompra)
    SELECT s.Id, N'Entrada', 12.000, N'Carga inicial de presentacion', '2026-12-20T14:00:00', u.Id, s.ProveedorId, s.PrecioCompra
    FROM StockItems s
    INNER JOIN Usuarios u ON u.Email = N'admin@patioelolvidado.local'
    WHERE s.Nombre IN (N'Fernet', N'Cerveza rubia', N'Carne picada', N'Papa', N'Aceite', N'Limon');
END

IF NOT EXISTS (SELECT 1 FROM Reservas)
BEGIN
    INSERT INTO Reservas (ClienteId, AmbienteId, Fecha, HoraInicio, HoraFin, Personas, Estado, CreadoPorUsuarioId)
    SELECT c.Id, a.Id, '2027-01-08', '20:00', '22:00', 2, N'Confirmada', u.Id
    FROM Clientes c
    INNER JOIN Ambientes a ON a.Nombre = N'Ambiente 1'
    INNER JOIN Usuarios u ON u.Email = N'cliente@patioelolvidado.local'
    WHERE c.Email = N'cliente@patioelolvidado.local';

    INSERT INTO Reservas (ClienteId, AmbienteId, Fecha, HoraInicio, HoraFin, Personas, Estado, CreadoPorUsuarioId)
    SELECT c.Id, a.Id, '2027-01-09', '21:00', '23:00', 5, N'Confirmada', u.Id
    FROM Clientes c
    INNER JOIN Ambientes a ON a.Nombre = N'Ambiente 1'
    INNER JOIN Usuarios u ON u.Email = N'admin@patioelolvidado.local'
    WHERE c.Email = N'ana.benitez@mail.local';

    INSERT INTO Reservas (ClienteId, AmbienteId, Fecha, HoraInicio, HoraFin, Personas, Estado, CreadoPorUsuarioId)
    SELECT c.Id, a.Id, '2027-01-10', '13:00', '15:00', 8, N'Confirmada', u.Id
    FROM Clientes c
    INNER JOIN Ambientes a ON a.Nombre = N'Ambiente 1'
    INNER JOIN Usuarios u ON u.Email = N'empleado@patioelolvidado.local'
    WHERE c.Email = N'pedro.sosa@mail.local';

    INSERT INTO Reservas (ClienteId, AmbienteId, Fecha, HoraInicio, HoraFin, Personas, Estado, CreadoPorUsuarioId)
    SELECT c.Id, a.Id, '2027-01-11', '20:00', '22:00', 4, N'Confirmada', u.Id
    FROM Clientes c
    INNER JOIN Ambientes a ON a.Nombre = N'Ambiente 2'
    INNER JOIN Usuarios u ON u.Email = N'admin@patioelolvidado.local'
    WHERE c.Nombre = N'Walk-in Mostrador';

    INSERT INTO Reservas (ClienteId, AmbienteId, Fecha, HoraInicio, HoraFin, Personas, Estado, CreadoPorUsuarioId)
    SELECT c.Id, a.Id, '2026-12-15', '20:00', '22:00', 2, N'Finalizada', u.Id
    FROM Clientes c
    INNER JOIN Ambientes a ON a.Nombre = N'Ambiente 1'
    INNER JOIN Usuarios u ON u.Email = N'admin@patioelolvidado.local'
    WHERE c.Email = N'cliente@patioelolvidado.local';
END

IF NOT EXISTS (SELECT 1 FROM Eventos)
BEGIN
    INSERT INTO Eventos (ClienteId, AmbienteId, Fecha, HoraInicio, HoraFin, Personas, Estado, CreadoPorUsuarioId)
    SELECT c.Id, a.Id, '2027-01-16', '20:00', '23:30', 10, N'Confirmada', u.Id
    FROM Clientes c
    INNER JOIN Ambientes a ON a.Nombre = N'Ambiente 1'
    INNER JOIN Usuarios u ON u.Email = N'admin@patioelolvidado.local'
    WHERE c.Email = N'familia.ruiz@mail.local';

    INSERT INTO Eventos (ClienteId, AmbienteId, Fecha, HoraInicio, HoraFin, Personas, Estado, CreadoPorUsuarioId)
    SELECT c.Id, a.Id, '2027-01-17', '21:00', '23:30', 8, N'Confirmada', u.Id
    FROM Clientes c
    INNER JOIN Ambientes a ON a.Nombre = N'Ambiente 2'
    INNER JOIN Usuarios u ON u.Email = N'empleado@patioelolvidado.local'
    WHERE c.Email = N'ana.benitez@mail.local';
END

IF NOT EXISTS (SELECT 1 FROM Pedidos)
BEGIN
    INSERT INTO Pedidos (Tipo, Estado, EstadoAntesDeCobrado, Subtotal, Total, ClienteId, VisitaContabilizada, CreadoPorUsuarioId, FechaCreacion, MesaId, Personas)
    SELECT N'Local', N'EnPreparacion', NULL, 4900.00, 4900.00, c.Id, 0, u.Id, '2026-12-21T23:10:00', NULL, 2
    FROM Clientes c
    INNER JOIN Usuarios u ON u.Email = N'empleado@patioelolvidado.local'
    WHERE c.Email = N'cliente@patioelolvidado.local';

    INSERT INTO DetallePedidos (PedidoId, ProductoId, Cantidad, PrecioUnitario)
    SELECT p.Id, pr.Id, 2, 1200.00
    FROM Pedidos p
    INNER JOIN Productos pr ON pr.Nombre = N'Empanada de carne'
    WHERE p.Estado = N'EnPreparacion';

    INSERT INTO DetallePedidos (PedidoId, ProductoId, Cantidad, PrecioUnitario)
    SELECT p.Id, pr.Id, 1, 2500.00
    FROM Pedidos p
    INNER JOIN Productos pr ON pr.Nombre = N'Limonada'
    WHERE p.Estado = N'EnPreparacion';

    INSERT INTO Pedidos (Tipo, Estado, EstadoAntesDeCobrado, Subtotal, Total, ClienteId, VisitaContabilizada, CreadoPorUsuarioId, FechaCreacion, MesaId, Personas)
    SELECT N'ParaLlevar', N'Listo', NULL, 11700.00, 11700.00, c.Id, 0, u.Id, '2026-12-21T22:40:00', NULL, NULL
    FROM Clientes c
    INNER JOIN Usuarios u ON u.Email = N'empleado@patioelolvidado.local'
    WHERE c.Nombre = N'Walk-in Mostrador';

    INSERT INTO DetallePedidos (PedidoId, ProductoId, Cantidad, PrecioUnitario)
    SELECT p.Id, pr.Id, 1, 8500.00
    FROM Pedidos p
    INNER JOIN Productos pr ON pr.Nombre = N'Milanesa napolitana'
    WHERE p.Estado = N'Listo';

    INSERT INTO DetallePedidos (PedidoId, ProductoId, Cantidad, PrecioUnitario)
    SELECT p.Id, pr.Id, 1, 3200.00
    FROM Pedidos p
    INNER JOIN Productos pr ON pr.Nombre = N'Cerveza rubia'
    WHERE p.Estado = N'Listo';

    INSERT INTO Pedidos (Tipo, Estado, EstadoAntesDeCobrado, Subtotal, Total, ClienteId, VisitaContabilizada, CreadoPorUsuarioId, FechaCreacion, MesaId, Personas)
    SELECT N'Local', N'Entregado', NULL, 14300.00, 14300.00, c.Id, 0, u.Id, '2026-12-21T21:15:00', NULL, 4
    FROM Clientes c
    INNER JOIN Usuarios u ON u.Email = N'empleado@patioelolvidado.local'
    WHERE c.Email = N'ana.benitez@mail.local';

    INSERT INTO DetallePedidos (PedidoId, ProductoId, Cantidad, PrecioUnitario)
    SELECT p.Id, pr.Id, 1, 12500.00
    FROM Pedidos p
    INNER JOIN Productos pr ON pr.Nombre = N'Bife de chorizo'
    WHERE p.Estado = N'Entregado';

    INSERT INTO DetallePedidos (PedidoId, ProductoId, Cantidad, PrecioUnitario)
    SELECT p.Id, pr.Id, 1, 1800.00
    FROM Pedidos p
    INNER JOIN Productos pr ON pr.Nombre = N'Cafe'
    WHERE p.Estado = N'Entregado';

    INSERT INTO Pedidos (Tipo, Estado, EstadoAntesDeCobrado, Subtotal, Total, ClienteId, VisitaContabilizada, CreadoPorUsuarioId, FechaCreacion, MesaId, Personas, PromocionId)
    SELECT N'Local', N'Cobrado', N'Entregado', 10000.00, 10000.00, c.Id, 1, u.Id, '2026-12-21T20:05:00', NULL, 3, promo.Id
    FROM Clientes c
    INNER JOIN Usuarios u ON u.Email = N'empleado@patioelolvidado.local'
    INNER JOIN Promociones promo ON promo.Nombre = N'Menu de la casa'
    WHERE c.Email = N'pedro.sosa@mail.local';

    INSERT INTO DetallePedidos (PedidoId, ProductoId, Cantidad, PrecioUnitario)
    SELECT p.Id, pr.Id, 1, 7200.00
    FROM Pedidos p
    INNER JOIN Productos pr ON pr.Nombre = N'Noquis con tuco'
    WHERE p.Estado = N'Cobrado' AND p.Tipo = N'Local';

    INSERT INTO DetallePedidos (PedidoId, ProductoId, Cantidad, PrecioUnitario)
    SELECT p.Id, pr.Id, 1, 2800.00
    FROM Pedidos p
    INNER JOIN Productos pr ON pr.Nombre = N'Flan casero'
    WHERE p.Estado = N'Cobrado' AND p.Tipo = N'Local';

    INSERT INTO Pedidos (Tipo, Estado, EstadoAntesDeCobrado, Subtotal, Total, ClienteId, VisitaContabilizada, CreadoPorUsuarioId, FechaCreacion, MesaId, Personas, PromocionId)
    SELECT N'ParaLlevar', N'Cobrado', N'Listo', 5000.00, 5000.00, c.Id, 1, u.Id, '2026-12-21T19:20:00', NULL, NULL, promo.Id
    FROM Clientes c
    INNER JOIN Usuarios u ON u.Email = N'cliente@patioelolvidado.local'
    INNER JOIN Promociones promo ON promo.Nombre = N'Por cada compra'
    WHERE c.Email = N'cliente@patioelolvidado.local';

    INSERT INTO DetallePedidos (PedidoId, ProductoId, Cantidad, PrecioUnitario)
    SELECT p.Id, pr.Id, 2, 2500.00
    FROM Pedidos p
    INNER JOIN Productos pr ON pr.Nombre = N'Limonada'
    WHERE p.Estado = N'Cobrado' AND p.Tipo = N'ParaLlevar';
END

IF NOT EXISTS (SELECT 1 FROM Caja WHERE Fecha = '2026-12-21')
    INSERT INTO Caja (Fecha, TotalEfectivo, TotalTarjeta, TotalTransferencia)
    VALUES ('2026-12-21', 10000.00, 5000.00, 0);

IF NOT EXISTS (SELECT 1 FROM Pagos)
BEGIN
    INSERT INTO Pagos (PedidoId, Metodo, Estado, Monto, FechaPago, CajaId)
    SELECT p.Id, N'Efectivo', N'Completado', 10000.00, '2026-12-21T21:00:00', c.Id
    FROM Pedidos p
    INNER JOIN Caja c ON c.Fecha = '2026-12-21'
    WHERE p.Estado = N'Cobrado' AND p.Tipo = N'Local';

    INSERT INTO Pagos (PedidoId, Metodo, Estado, Monto, FechaPago, CajaId)
    SELECT p.Id, N'Tarjeta', N'Completado', 5000.00, '2026-12-21T19:45:00', c.Id
    FROM Pedidos p
    INNER JOIN Caja c ON c.Fecha = '2026-12-21'
    WHERE p.Estado = N'Cobrado' AND p.Tipo = N'ParaLlevar';
END

IF NOT EXISTS (SELECT 1 FROM Fichajes)
BEGIN
    INSERT INTO Fichajes (EmpleadoId, EntradaUtc, SalidaUtc, Horas, Tipo)
    SELECT e.Id, '2026-12-20T15:00:00', '2026-12-20T23:00:00', 8.0000, N'Reloj'
    FROM Empleados e WHERE e.Nombre = N'Lucia Fernandez';

    INSERT INTO Fichajes (EmpleadoId, EntradaUtc, SalidaUtc, Horas, Tipo)
    SELECT e.Id, '2026-12-20T14:00:00', '2026-12-20T22:00:00', 8.0000, N'Reloj'
    FROM Empleados e WHERE e.Nombre = N'Martin Gomez';

    INSERT INTO Fichajes (EmpleadoId, EntradaUtc, SalidaUtc, Horas, Tipo)
    SELECT e.Id, '2026-12-21T15:00:00', '2026-12-21T23:00:00', 8.0000, N'Manual'
    FROM Empleados e WHERE e.Nombre = N'Empleado Dev';
END
GO
