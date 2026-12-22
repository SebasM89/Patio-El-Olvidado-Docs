# Entidades

## Usuario
- id
- nombre
- email (único entre cuentas, cualquier estado, y no reutiliza el email de un proveedor; comparación trim, sin distinguir mayúsculas; `UX_Usuarios_Email`)
- passwordHash (NVARCHAR(255) NULL; obligatorio si AuthProvider ∈ {Local, LocalAndGoogle} — CK_Usuarios_Password_PorProvider)
- googleSub (NVARCHAR(128) NULL; sub de Google OpenID; único filtrado UX_Usuarios_GoogleSub WHERE GoogleSub IS NOT NULL)
- authProvider (NVARCHAR(20) NOT NULL DEFAULT N'Local'; CHECK Local | Google | LocalAndGoogle)
- rolId
- estado
- ultimoAcceso
- intentosFallidos
- bloqueadoHasta
- Sin tablas nuevas para OAuth; RefreshTokens / PasswordResetTokens sin cambios.

## Rol
- id
- nombre (único)
- descripcion

## Permiso
- id
- codigo (único)
- nombre
- descripcion

## RolPermiso
- rolId
- permisoId

## RefreshToken
- id
- usuarioId
- token (único)
- expiresAt
- createdAt
- revokedAt
- replacedByToken

## PasswordResetToken
- id
- usuarioId
- token (único)
- expiresAt
- createdAt
- usedAt

## Administrador

## Puesto (tabla Puestos)
- id INT IDENTITY PK
- nombre NVARCHAR(100) NOT NULL, único (UX_Puestos_Nombre)
- Sin Activo y sin ABM. Catálogo semilla: Mozo, Moza, Cocinero, Cajera, Cocinera, Bachero, Encargado, Pastelera, Ayudante de cocina.

## Empleado
- id
- nombre
- puestoId (FK opcional legado → Puestos ON DELETE NO ACTION; obligatorio en altas nuevas)
- telefono (opcional)
- tarifaHora (> 0)
- horasTrabajadas (≥ 0; se incrementa al cerrar fichaje)
- usuarioId (opcional, único → Usuarios; puede referenciar cualquier rol)
- activo (soft-delete)
- **Invariante (RN-16):** al crear Usuario rol Empleado o promover a Empleado, la misma transacción crea la ficha vinculada o reutiliza/vincula una ficha existente sin usuario. `puestoId` debe existir en Puestos. `tarifaHora` > 0. El módulo Empleados no crea fichas. Al cambiar de rol, la ficha sigue vinculada: `usuarioId` NO se pone en null (sin soft-delete del Empleado). `Empleados.UsuarioId` puede apuntar a un Usuario de cualquier rol.

## Fichaje
- id
- empleadoId
- entradaUtc
- salidaUtc (nullable mientras abierto)
- horas (nullable; al cerrar = salida − entrada)
- tipo (NVARCHAR(10) NOT NULL DEFAULT N'Reloj'; Reloj | Manual). Manual exige salidaUtc y horas > 0.

## Liquidacion
- id
- empleadoId
- periodoDesde / periodoHasta (date UTC)
- horas
- tarifaHoraSnapshot
- monto (horas × tarifa al generar)
- generadaEnUtc
- generadaPorUsuarioId (Admin)

## Cliente
- id
- nombre
- telefono (obligatorio, único entre fichas Cliente; la comparación usa solo dígitos e ignora el prefijo +54 o 549; el valor se guarda recortado y `IX_Clientes_Telefono` no es único)
- email (opcional, único si no null)
- visitas (≥ 0; se incrementa al cobro completo del pedido)
- usuarioId (opcional, único → Usuarios rol Cliente)
- activo (soft-delete)
- **Invariante (RN-16):** si el Usuario deja de ser Cliente, `usuarioId = null` y `activo = 0` (sin hard-delete). Democión a Cliente no auto-crea fila Clientes.

## Producto
- id
- nombre
- descripcion
- precio
- categoria
- imagen
- etiquetas
- activo

## Pedido
- id
- tipo (Local | ParaLlevar)
- estado NVARCHAR(30) NOT NULL (EnPreparacion | Listo | Entregado | Cobrado | Cancelado). CHECK CK_Pedidos_Estado
- estadoAntesDeCobrado NVARCHAR(30) NULL (interno: EnPreparacion | Listo | Entregado; snapshot al pasar a Cobrado, también si el Cliente cobra en EnPreparacion). CHECK CK_Pedidos_EstadoAntesDeCobrado (NULL o EnPreparacion | Listo | Entregado). No va a PedidoDto. Al anular y reabrir saldo se restaura el snapshot y la columna queda NULL.
- subtotal
- total (puede ser menor al subtotal por RN-05 fidelización 10%)
- clienteId (opcional, FK Clientes ON DELETE SET NULL)
- visitaContabilizada (idempotencia del ++visitas al cobro)
- creadoPorUsuarioId
- fechaCreacion
- mesaId INT NULL, FK Mesas ON DELETE NO ACTION (FK_Pedidos_Mesas). Legado: se conserva la columna, FK_Pedidos_Mesas, IX_Pedidos_MesaId y CK_Pedidos_MesaPorTipo. Pedidos nuevos ya no usan mesa: las altas persisten MesaId null. Local legado puede tener MesaId; ParaLlevar nunca lleva mesa. CHECK CK_Pedidos_MesaPorTipo: (Tipo = N'ParaLlevar' AND MesaId IS NULL) OR (Tipo = N'Local'). Índice filtrado IX_Pedidos_MesaId WHERE MesaId IS NOT NULL. Sin UNIQUE de mesa. Sin backfill.
- personas INT NULL. CHECK CK_Pedidos_Personas: Personas IS NULL OR (Personas >= 1 AND Personas <= 100). CHECK CK_Pedidos_PersonasPorTipo: (Tipo = N'ParaLlevar' AND Personas IS NULL) OR (Tipo = N'Local'). Local legado puede quedar Personas NULL. Sin backfill. Sin índice. Sin FK. ParaLlevar siempre Personas NULL.
- API/UI: alta y edición Local exigen `personas` 1..100; Local sin personas o null → 400 «El pedido Local requiere la cantidad de personas.»; fuera de 1..100 → 400 «Personas debe estar entre 1 y 100.» ParaLlevar persiste Personas null aunque el body las traiga. `mesaId` del body se ignora y se persiste MesaId null. `PedidoDto` y `CajaVentaCobradaDto` exponen `personas`. `/pedidos` y `/caja` muestran personas (o «Sin personas»), no mesa.
- promocionId INT NULL, FK Promociones ON DELETE NO ACTION (FK_Pedidos_Promociones). Índice filtrado IX_Pedidos_PromocionId WHERE PromocionId IS NOT NULL. Opcional. En pedido de menú no cambia subtotal ni total. El reclamo del Cliente (pedido aparte) se reconoce por un pedido propio con ese PromocionId y estado distinto de Cancelado: cada promoción se reclama una sola vez por cliente mientras ese pedido no esté Cancelado. Un Cancelado no consume el reclamo.

## DetallePedido
- id
- pedidoId
- productoId
- cantidad
- precioUnitario (snapshot)

## Pago
- id
- pedidoId (FK Pedido)
- metodo (Efectivo | Tarjeta | Transferencia)
- estado (Completado | Anulado)
- monto
- fechaPago (UTC)
- cajaId (FK Caja)

## AuditoriaLog

## ConfiguracionSistema

## Reserva
- id
- clienteId (FK Clientes ON DELETE NO ACTION)
- ambienteId INT NOT NULL, FK Ambientes ON DELETE NO ACTION (FK_Reservas_Ambientes). La reserva ocupa capacidad del ambiente (personas), no mesas.
- fecha (DATE, día civil, no UTC)
- horaInicio (TIME; horario de llegada que indica el usuario)
- horaFin (TIME; interno. En alta y edición: horaInicio + 90 minutos. CHECK CK_Reservas_HoraFin: HoraFin > HoraInicio. Filas ya persistidas conservan su HoraFin hasta editarlas)
- personas (1..100; CHECK CK_Reservas_Personas: Personas > 0 AND Personas <= 100; no mayor que el tope del ambiente)
- estado (Confirmada | Cancelada | Finalizada)
- pedidoId INT NULL, FK Pedidos ON DELETE NO ACTION (FK_Reservas_Pedidos). Al cobro completo del pedido vinculado, la Confirmada deja de ocupar cupo (RN-06) sin pasar a Finalizada.
- creadoPorUsuarioId (FK Usuarios ON DELETE NO ACTION)
- fechaCreacion (DATETIME2, default SYSUTCDATETIME())
- índice IX_Reservas_AmbienteId_Fecha (AmbienteId, Fecha)
- Sin MesaId. Sin tabla ReservaMesas.
- `fecha`, `horaInicio` y `horaFin` se interpretan en America/Argentina/Cordoba (en Windows, Argentina Standard Time si IANA no resuelve). No son UTC. La UI muestra `horaInicio` como horario de llegada.
- GET de listado o detalle puede persistir el paso de Confirmada a Finalizada cuando ahoraLocal >= Fecha+HoraFin. Cancelada no se modifica.

## Caja
- id
- fecha (date UTC, única = un registro/día)
- totalEfectivo
- totalTarjeta
- totalTransferencia
- total (derivado = suma de los tres)
## Inventario

### StockItem (tabla StockItems)
- id INT IDENTITY PK
- nombre NVARCHAR(100) NOT NULL, único (UX_StockItems_Nombre)
- descripcion NVARCHAR(300) NULL
- unidad NVARCHAR(10) NOT NULL, nombre del enum (Unidad | Kg | g | L | ml | Botella | Lata | Caja | Docena | Barril)
- cantidadActual DECIMAL(12,3) NOT NULL DEFAULT 0, CHECK >= 0
- stockMinimo DECIMAL(12,3) NOT NULL DEFAULT 0, CHECK >= 0. En el alta debe ser mayor a cero y no mayor que la cantidad inicial. En la edición sigue siendo mayor a cero y, si la cantidad actual es mayor a cero, no puede superarla.
- activo BIT NOT NULL DEFAULT 1
- version ROWVERSION NOT NULL
- índice IX_StockItems_Activo (Activo)
- proveedorId INT NULL, FK Proveedores ON DELETE NO ACTION (FK_StockItems_Proveedores). En el alta es obligatorio; los ítems previos pueden seguir sin habitual hasta editarlos. Independiente de MovimientosStock.ProveedorId. El habitual puede apuntar a un proveedor luego dado de baja. Sin CHECK extra.
- índice filtrado IX_StockItems_ProveedorId (ProveedorId) WHERE ProveedorId IS NOT NULL
- precioCompra DECIMAL(10,2) NULL. CHECK CK_StockItems_PrecioCompra (PrecioCompra IS NULL OR PrecioCompra > 0). Último precio de compra. Sin DEFAULT distinto de NULL. Sin índice extra. Ítems previos pueden seguir en NULL.
- Sin FK a Productos. Sin semilla.

### MovimientoStock (tabla MovimientosStock)
- id INT IDENTITY PK
- stockItemId INT NOT NULL, FK StockItems ON DELETE NO ACTION
- tipo NVARCHAR(10) NOT NULL, nombre del enum (Entrada | Salida)
- cantidad DECIMAL(12,3) NOT NULL, CHECK > 0
- motivo NVARCHAR(200) NULL
- fechaUtc DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME()
- registradoPorUsuarioId INT NOT NULL, FK Usuarios ON DELETE NO ACTION
- proveedorId INT NULL, FK Proveedores ON DELETE NO ACTION. Solo entradas: CHECK CK_MovimientosStock_ProveedorSoloEntrada (ProveedorId IS NULL OR Tipo = N'Entrada'). Independiente del proveedor habitual de StockItems.ProveedorId.
- precioCompra DECIMAL(10,2) NULL. CHECK CK_MovimientosStock_PrecioCompra (PrecioCompra IS NULL OR PrecioCompra > 0). Solo entradas: CHECK CK_MovimientosStock_PrecioSoloEntrada (PrecioCompra IS NULL OR Tipo = N'Entrada'). Históricos de Entrada con precio null siguen válidos. Sin backfill. Sin índice extra.
- índice IX_MovimientosStock_StockItemId_FechaUtc (StockItemId, FechaUtc DESC)
- índice filtrado IX_MovimientosStock_ProveedorId (ProveedorId) WHERE ProveedorId IS NOT NULL
- Sin semilla.

## Proveedor (tabla Proveedores)
- id INT IDENTITY PK
- nombre NVARCHAR(100) NOT NULL, único (UX_Proveedores_Nombre)
- contacto NVARCHAR(100) NULL
- telefono NVARCHAR(30) NULL (opcional; único en la plataforma si está informado: fichas Cliente, otros proveedores y empleados; vacíos no chocan)
- email NVARCHAR(150) NULL (opcional; único en el sistema si está informado: otras cuentas y otros proveedores; vacíos no chocan; sin índice único SQL)
- notas NVARCHAR(300) NULL
- activo BIT NOT NULL DEFAULT 1
- índice IX_Proveedores_Activo (Activo)
- Sin ROWVERSION, sin CUIT. Semilla única: `Otro`, activo, para minorista o compra ocasional en el alta de inventario. No asigna ítems existentes.

## Promocion (tabla Promociones)
- id INT IDENTITY PK
- nombre NVARCHAR(100) NOT NULL
- descripcion NVARCHAR(500) NOT NULL
- tipo NVARCHAR(20) NOT NULL. CHECK CK_Promociones_Tipo (Comida | Bebida | Picada | Comida y bebida). Catálogo propio: Producto.Categoria es texto libre y no incluye Picada, Comida y bebida ni una categoría Comida.
- alcance NVARCHAR(20) NOT NULL DEFAULT Cliente. CHECK CK_Promociones_Alcance (Cliente | General). Cliente usa el múltiplo de compras. General aplica a cualquier pedido, con o sin cliente, y no usa el múltiplo. Filas previas quedan Cliente.
- comprasCada INT NOT NULL. CHECK CK_Promociones_ComprasCada (ComprasCada >= 1). Con alcance Cliente, cada cuántas compras cobradas se activa. Con General se guarda y no condiciona.
- vigenteDesde DATE NOT NULL
- vigenteHasta DATE NOT NULL
- activo BIT NOT NULL DEFAULT 1
- CHECK CK_Promociones_Vigencia (VigenteHasta >= VigenteDesde)
- índice IX_Promociones_Activo_Vigencia (Activo, VigenteDesde, VigenteHasta)
- Sin unicidad de nombre, sin ROWVERSION
- Baja lógica: Activo = 0. No hay DELETE físico en el esquema.
- El pedido puede guardar PromocionId. No cambia subtotal, total ni visitas.
- Filas ya existentes sin tipo quedan Tipo = Comida y ComprasCada = 5. No se borran.
- Semilla de desarrollo (si el nombre no existe; si quedó el nombre viejo, se renombra): «Cada 5 compras: comida» (Comida, 5), «Por cada compra» (Bebida, 1), «Cada 3 compras: picada» (Picada, 3), «Cortesía de la casa» (General, Comida y bebida) y «Menú de la casa» (General, Comida). Vigencia 2026-01-01 a 2028-12-31, activas. No crea clientes ni pedidos. Con al menos un pedido Cobrado, el cliente ve «Por cada compra»; la de comida en 5, 10, 15… y la de picada en 3, 6, 9… Las dos generales se ven siempre.

## PromocionProducto (tabla PromocionProductos)
- promocionId INT NOT NULL, FK Promociones ON DELETE NO ACTION (FK_PromocionProductos_Promociones)
- productoId INT NOT NULL, FK Productos ON DELETE NO ACTION (FK_PromocionProductos_Productos)
- PK (PromocionId, ProductoId). Una fila por comida incluida. Sin cantidad, sin precio, sin ROWVERSION.
- índice IX_PromocionProductos_ProductoId (ProductoId)
- El alta y la edición exigen al menos un producto activo y no repiten el mismo. No hay tope. Una promoción activa sin comida activa pasa a inactiva.
- No es un ítem de inventario: StockItems sigue sin FK a Productos.
- Si Promociones todavía tiene ProductoId, el seeder copia ese valor a una fila y después elimina la columna, el índice IX_Promociones_ProductoId y la FK FK_Promociones_Productos. No borra promociones.

## ClientePromocion (tabla ClientePromociones)
- id INT IDENTITY PK
- clienteId INT NOT NULL, FK Clientes ON DELETE NO ACTION
- promocionId INT NOT NULL, FK Promociones ON DELETE NO ACTION
- comprasAlActivar INT NOT NULL, CHECK >= 1. Último múltiplo materializado (la cantidad de compras cobradas en ese momento).
- ciclos INT NOT NULL, CHECK >= 1. comprasAlActivar / ComprasCada de esa activación.
- activadaUtc DATETIME2 NOT NULL
- actualizadaUtc DATETIME2 NOT NULL
- único UX_ClientePromociones_Cliente_Promocion (ClienteId, PromocionId)
- índice IX_ClientePromociones_PromocionId (PromocionId)
- Sin ROWVERSION, sin semilla. La consulta del cliente la inserta o actualiza al cumplir el múltiplo. No se borra entre múltiplos. No escribe Pedidos ni Clientes.Visitas.

## Ambiente (tabla Ambientes)
- id INT IDENTITY PK
- nombre NVARCHAR(100) NOT NULL, único (UX_Ambientes_Nombre)
- capacidadMaxima INT NOT NULL. CHECK CK_Ambientes_CapacidadMaxima (CapacidadMaxima = 100)
- Sin Activo, sin ABM y sin ROWVERSION
- Semilla: Ambiente 1 y Ambiente 2, CapacidadMaxima 100. Insertar si no existen por Nombre.

## Mesa
- id
- numero (único, mayor a cero)
- capacidad (> 0)
- ubicacion (opcional, máx. 100)
- ambienteId INT NOT NULL, FK Ambientes ON DELETE NO ACTION (FK_Mesas_Ambientes). Índice IX_Mesas_AmbienteId. Ubicacion no cambia.
- Sin Activo y sin baja. El catálogo queda como legado. La UI de `/reservas` no da de alta ni edita mesas. La reserva indica personas y ocupa el ambiente, no la mesa.
- Catálogo semilla: números 1–4, capacidades 2, 4, 4, 6, AmbienteId = Ambiente 1. Semilla sin cambios si ya hay mesas.
- Backfill: mesas existentes (incluidas 1–4 y cualquier extra) quedan en Ambiente 1. Después AmbienteId NOT NULL. Si la suma de capacidades de Ambiente 1 supera 100, no se borran mesas.
- Pedidos.MesaId referencia Mesas(Id) ON DELETE NO ACTION. La columna queda como legado: pedidos nuevos ya no usan mesa y persisten MesaId null. Local legado puede conservar MesaId. Reservas y eventos no referencian Mesas.

## ReservaMesa (tabla ReservaMesas)
- Retirada. No existe en el esquema canónico. El parche de bases existentes dropea la tabla, sus FKs e índices después de completar Reservas.AmbienteId. No borra filas de Reservas ni de Mesas.

## Evento (tabla Eventos)
- id INT IDENTITY PK
- clienteId INT NOT NULL, FK Clientes ON DELETE NO ACTION (FK_Eventos_Clientes)
- ambienteId INT NOT NULL, FK Ambientes ON DELETE NO ACTION (FK_Eventos_Ambientes)
- fecha DATE NOT NULL (día civil, no UTC)
- horaInicio TIME NOT NULL, horaFin TIME NOT NULL. CHECK CK_Eventos_HoraFin (HoraFin > HoraInicio)
- personas INT NOT NULL. CHECK CK_Eventos_Personas (Personas > 0 AND Personas <= 100)
- estado NVARCHAR(30) NOT NULL. CHECK CK_Eventos_Estado (Confirmada | Cancelada | Finalizada). Mismos literales que EstadoReserva.
- creadoPorUsuarioId INT NOT NULL, FK Usuarios ON DELETE NO ACTION (FK_Eventos_Usuarios)
- fechaCreacion DATETIME2 NOT NULL, default SYSUTCDATETIME()
- índices IX_Eventos_Fecha (Fecha), IX_Eventos_AmbienteId_Fecha (AmbienteId, Fecha), IX_Eventos_ClienteId (ClienteId)
- Sin ReservaId. Sin DELETE físico. Sin cambio de columnas: ya tiene AmbienteId. El evento ocupa capacidad del ambiente, no mesas.

## EventoMesa (tabla EventoMesas)
- Retirada. No existe en el esquema canónico. El parche de bases existentes dropea la tabla, sus FKs e índices. No borra filas de Eventos ni de Mesas.

## Notificacion (tabla Notificaciones)
- id INT IDENTITY PK
- usuarioId INT NOT NULL, FK Usuarios ON DELETE NO ACTION
- titulo NVARCHAR(120) NOT NULL
- mensaje NVARCHAR(500) NOT NULL
- tipo NVARCHAR(20) NOT NULL, nombre del enum (solo StockAlerta). CHECK CK_Notificaciones_Tipo
- leida BIT NOT NULL DEFAULT 0
- leidaUtc DATETIME2 NULL
- fechaUtc DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME()
- stockItemId INT NOT NULL, FK StockItems ON DELETE NO ACTION
- movimientoStockId INT NOT NULL, FK MovimientosStock ON DELETE NO ACTION
- índice IX_Notificaciones_UsuarioId_FechaUtc (UsuarioId, FechaUtc DESC)
- índice filtrado IX_Notificaciones_UsuarioId_NoLeidas (UsuarioId) WHERE Leida = 0
- único UX_Notificaciones_Usuario_Movimiento (UsuarioId, MovimientoStockId)
- Sin ROWVERSION, sin semilla. No agrega columnas a StockItems ni a MovimientosStock.

## HistoriaRestaurante (tabla dbo.HistoriaRestaurante)
- Una sola fila. Sin IDENTITY, sin Activo, sin ROWVERSION, sin índices extra.
- Id INT NOT NULL PK (PK_HistoriaRestaurante). CHECK CK_HistoriaRestaurante_Singleton (Id = 1)
- Titulo NVARCHAR(120) NOT NULL. CHECK CK_HistoriaRestaurante_Titulo (LEN(Titulo) BETWEEN 1 AND 120)
- Texto NVARCHAR(4000) NOT NULL. CHECK CK_HistoriaRestaurante_Texto (LEN(Texto) BETWEEN 1 AND 4000)
- ActualizadoUtc DATETIME2 NULL (NULL en la semilla)
- ActualizadoPorUsuarioId INT NULL, FK FK_HistoriaRestaurante_Usuarios → Usuarios(Id) ON DELETE NO ACTION (NULL en la semilla)
- Semilla solo si no existe Id = 1. Si la fila ya existe, no se actualizan título ni texto. El texto demo usa secciones (`# título`), párrafos y marcadores `[img:/fotos/archivo.jpg|leyenda]` que el front interpreta en `/historia`.
  - Id = 1
  - Titulo = N'Patio El Olvidado — Tradición cordobesa'
  - Texto = narrativa cordobesa con imágenes bajo `/fotos/` (semilla en `Script-BD-Patio-El-Olvidado.sql`, `.cursor/scripts/apply-historia-semilla.ps1` o `.sql` para actualizar placeholders en local/DEV)
  - ActualizadoUtc y ActualizadoPorUsuarioId NULL
- No agrega columnas a Usuarios ni a otras tablas.
