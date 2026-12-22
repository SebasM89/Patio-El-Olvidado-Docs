RN-01
Un usuario debe autenticarse para operar.

RN-02
Después de 3 intentos fallidos el acceso queda bloqueado 30 segundos.

RN-03
Solo el administrador puede modificar el menú.

RN-04
Solo se pueden modificar pedidos en estado EnPreparacion.

RN-05
La quinta visita genera un descuento automático.

RN-06
Una reserva ocupa capacidad del ambiente, no mesas. Se indica personas, un ambiente (tope 100), fecha y horario de llegada. El usuario no indica hasta qué hora. La franja interna dura 90 minutos: HoraFin = HoraInicio + 90 minutos (el default de formulario era 20:00–21:30). Si esa suma cruza medianoche → 400. Reservas ya persistidas conservan su HoraFin hasta que se editen. En el mismo ambiente, fecha y horario superpuesto (inicioA < finB e inicioB < finA; el contacto de extremos no es solape), el pico concurrente de Personas de reservas Confirmadas y eventos Confirmados, excluyendo el propio registro en edición, más las personas de la solicitud, no puede superar CapacidadMaxima (100). El pico se mide en cada instante de la franja, no como suma ingenua de todos los que tocan el intervalo. Personas fuera de 1..100 o mayor que el tope → 400. Si el cupo no alcanza, alta y edición responden 409: «No hay capacidad libre en {ambiente} para {personas} personas en ese horario. Quedan {capacidadDisponible}.» Cancelada y Finalizada no ocupan. Un ambiente sin mesas no bloquea. La edición excluye el propio registro del chequeo. Una Confirmada pasa a Finalizada cuando ahoraLocal >= Fecha+HoraFin en America/Argentina/Cordoba (en Windows, Argentina Standard Time si IANA no resuelve). Cancelada no se toca. No se crea ni edita si la franja interna ya venció. Staff puede finalizar a mano una Confirmada vigente.

RN-07
Los empleados solo pueden registrar sus propias horas.

RN-08
Los pagos actualizan automáticamente la caja.

RN-09
La cantidad actual de un ítem solo cambia al registrar un movimiento, en la misma transacción. La cantidad actual no puede quedar negativa. Los movimientos no se modifican ni se eliminan.

RN-10
Solo el administrador crea, edita y registra movimientos de inventario. El empleado consulta. El cliente no accede.

RN-11
Solo Admin crea, edita y da de baja proveedores desde Usuarios. Empleado consulta el nombre en Inventario; no accede al catálogo ni a /usuarios. Cliente no accede. En el alta el proveedor habitual es obligatorio y puede ser Otro, para un minorista o una compra ocasional. En la edición el habitual puede quedar vacío. Asignar o cambiar exige existente; si el id cambia, debe estar activo. Reenviar el mismo habitual inactivo se permite. Salida sin proveedor. Si un movimiento indica proveedor, debe existir y estar activo. Alta inicial con cantidad y proveedor graba ese ProveedorId en el movimiento. El vínculo del movimiento se fija al insertar y no se modifica. Cambiar el habitual no reescribe movimientos.

RN-12
Cada ítem tiene stock mínimo obligatorio y mayor a cero. En el alta la cantidad inicial es obligatoria y mayor a cero, y el stock mínimo no puede ser mayor que esa cantidad inicial. En la edición, si la cantidad actual es mayor a cero, el stock mínimo no puede ser mayor que esa cantidad actual; si la cantidad actual es cero, el mínimo solo debe seguir siendo mayor a cero. Cuando un movimiento deja un ítem activo en alerta (cantidad actual menor o igual al mínimo) y antes no lo estaba, se graba un aviso in-app por cada usuario con rol Admin y estado Activo, en la misma transacción. Si ya estaba en alerta, no se duplica. Una salida rechazada por cantidad actual, el alta inicial, la edición del mínimo y una entrada que no cruza el umbral no generan aviso. Sin administradores activos el movimiento igual se registra. No hay correo, alta manual ni borrado. Admin y Empleado consultan y marcan como leídas o no leídas solo las propias. El cliente no accede.

RN-13
Solo el administrador crea, edita y da de baja lógica a promociones. El empleado no accede. Cada promoción tiene tipo (Comida, Bebida, Picada o Comida y bebida), las comidas del menú que incluye, nombre, texto, vigencia y ComprasCada (entero mayor o igual a 1). El tipo es un catálogo propio: Producto.Categoria es texto libre y no cubre Picada, Comida y bebida ni una categoría Comida. La comida incluida es uno o más Productos activos. Se puede elegir cualquier cantidad, sin tope. Un producto inactivo o inexistente no se puede asignar, y no se admite repetir el mismo. El alta y la edición, también al reactivar, exigen al menos uno activo; filas viejas pueden seguir sin producto hasta editarlas. Si el administrador desactiva un producto del menú (baja lógica o edición con Activo = 0), en la misma transacción pasan a inactivas todas las promociones activas que incluyen ese producto. Reactivar el producto no reactiva esas promociones. No usa el stock de inventario. El cliente consulta solo las suyas activas: Activo, la vigencia incluye la fecha UTC de hoy, y sus compras completadas son un múltiplo positivo de ComprasCada (si ComprasCada es 5, las ve con 5, 10 o 15 compras; con 4, 6 o 9 no). Una compra que cuenta es un pedido de su ficha en estado Cobrado, tanto Local como ParaLlevar. No cuentan EnPreparacion, Listo, Entregado ni Cancelado, ni pedidos sin cliente, ni los de otra ficha. Listo y Entregado no son la compra saldada: Cobrado es el pedido cobrado (RN-17). Sin ficha de cliente no hay compras y no ve promociones. Al cumplir el múltiplo, la consulta del cliente materializa el vínculo en ClientePromociones (ComprasAlActivar y Ciclos). No se borra si después deja de estar en el múltiplo: deja de verla hasta el próximo. Una promoción no modifica el subtotal ni el total del pedido, no escribe Clientes.Visitas y no se combina con el descuento de RN-05. No hay cupón, código, campaña ni descuento monetario. El alcance es Cliente o General. General está activa para todos mientras esté vigente, sin mirar compras, y también entra en un pedido sin cliente. El personal (Admin y Empleado), al crear o editar un pedido en EnPreparacion, puede elegir una promoción vigente: las generales, o las de alcance Cliente si la ficha del pedido ya cumple el múltiplo. Sin ficha solo quedan las generales. El Cliente no la asigna. Pedidos.PromocionId es opcional y no cambia subtotal, total ni visitas. El empleado sigue sin el catálogo de promociones.

RN-14
Hay una sola historia. Solo Admin edita título y texto. Admin, Empleado y Cliente autenticados consultan. No hay alta, baja ni lectura sin sesión. No es el historial de consumo (CU09 /mi-historial no se toca). El texto no modifica precios, pedidos ni promociones.

RN-15
Login con Google: auto-alta solo como Cliente (usuario + fila Clientes) cuando el email no existe. Si el email ya existe y `email_verified`, se vincula `GoogleSub` sin cambiar el Rol (sin elevación). Admin/Empleado solo por link, nunca por auto-alta. Token inválido o email no verificado → rechazo. RN-02 no aplica a fallos de Google.

RN-16
Promoción / democión de roles (solo Admin, módulo Usuarios): Auth Google nunca eleva `RolId`. Primer login Google → siempre Cliente. Admin/Empleado solo tras que un Admin cambie el rol en Usuarios. Al salir de Cliente hacia Admin|Empleado: en la misma transacción `Clientes.UsuarioId = null` y `Activo = 0` (sin hard-delete). Al crear Usuario rol Empleado o promover a Empleado: si la cuenta ya tiene ficha vinculada, se reutiliza (no se pide puesto ni tarifa); si no, la misma transacción crea la ficha vinculada o vincula una ficha existente sin usuario. `PuestoId` debe existir en Puestos. `TarifaHora` > 0. No hay alta de fichas fuera de Usuarios. Las fichas sin usuario se gestionan en Usuarios (sección Fichas sin cuenta, visible si hay filas, y panel Ficha). En el listado de Usuarios la Ficha es el único punto de edición de cuenta, ficha de personal y proveedor; la fila no tiene acción Editar. Al cambiar de rol, la ficha de empleado sigue vinculada: `Empleados.UsuarioId` no se pone en null (sin soft-delete del Empleado). `Empleados.UsuarioId` puede apuntar a un Usuario de cualquier rol. Guardar la Ficha reenvía el `UsuarioId` actual; no se desvincula una ficha ya ligada. Si hay ficha ligada, `Empleados.Nombre` es `Usuarios.Nombre`: Guardar cuenta lo reescribe en la misma transacción; Guardar ficha ignora un nombre distinto y persiste el de la cuenta. Al vincular una ficha existente, el nombre pasa a ser el de la cuenta. Las fichas sin cuenta conservan `Nombre` editable. GET no escribe. Democión a Cliente: solo cambia `RolId`; no auto-crea fila Clientes. Se conserva el bloqueo del último Admin activo. Al cambiar rol se revocan los refresh tokens del usuario (igual que en desactivación). `/mis-horas` y `/api/empleados/me*` siguen solo para rol Empleado.

RN-17
Al cobro completo (suma Completado + 0.01 >= Total) el pedido pasa a Cobrado, también desde EnPreparacion. Cobro parcial no cambia el estado. Al cobro completo se guarda el estado previo real en EstadoAntesDeCobrado (EnPreparacion | Listo | Entregado). Cobrado es terminal para cocina: no se edita, no se cancela, no se cobra de nuevo. `PATCH /estado` responde 409. Solo Admin anula pagos. Si la anulación deja saldo > 0.01, el pedido vuelve a EstadoAntesDeCobrado (incluye EnPreparacion) y esa columna queda NULL. RN-05 y RN-08 se mantienen; anulación no resta visitas. PATCH o PUT sobre un pedido Cobrado responden 409. Un pedido Listo saldado ya es Cobrado y no se marca Entregado. Staff cobra solo Listo o Entregado, con parcial permitido; EnPreparacion → 409. El cobro de EnPreparacion queda reservado al Cliente sobre pedidos propios. El Cliente paga el saldo completo; un parcial responde 400 «El cliente debe pagar el saldo completo.» Pedido ajeno → 404. El Cliente no anula. GET /api/pagos como Cliente → 403.

RN-18
El precio de compra es de Inventario, unitario en la unidad del ítem y distinto del precio de venta de Menú. En el alta es obligatorio y mayor a cero; el movimiento Alta inicial lo guarda y el ítem queda con ese precio. Cada Entrada posterior exige precio mayor a cero y, en la misma transacción, pisa StockItems.PrecioCompra. Una Salida no lleva precio; si llega un valor responde 400 y no cambia el precio del ítem. El precio del ítem no se edita a mano. Los movimientos son inmutables (RN-09). Ítems y movimientos previos pueden tener precio null. Admin registra; Empleado consulta; Cliente no accede.

RN-19
Un pedido Local indica cantidad de personas (entero 1..100). Un pedido ParaLlevar no pide personas y persiste `Personas` null aunque el body las traiga. El legado Local puede tener `Personas` null; no hay backfill. Alta y edición no piden mesa: si el body trae `mesaId`, se ignora y se persiste `MesaId` null. Local sin personas o personas null → 400 «El pedido Local requiere la cantidad de personas.» Local personas < 1 o > 100 → 400 «Personas debe estar entre 1 y 100.» Local→ParaLlevar limpia personas; ParaLlevar→Local exige personas. Edición solo en EnPreparacion (RN-04). Pedidos no ocupan cupo ni cruzan RN-06. `MesaId`, FK, índice y `CK_Pedidos_MesaPorTipo` se conservan como legado.

RN-20
Un evento lo gestionan Admin y Empleado. Se indica personas y un ambiente (Ambiente 1 o 2, tope 100). El cupo se calcula igual que en reservas: pico concurrente de personas Confirmadas del ambiente (RN-06). Personas no supera 100 ni el tope del ambiente. Un ambiente sin mesas no bloquea. Cancelada y Finalizada no ocupan. El Cliente no opera eventos. Las reservas (CU08) se conservan.

RN-21
Un pedido de menú (comida, bebida u otro producto del catálogo) en EnPreparacion o Listo pasa a Cancelado solo cuando ya cumplió 2 horas desde FechaCreacion UTC. El barrido corre al listar, consultar, editar, cambiar estado, cobrar y consultar historial, y también cada minuto en segundo plano. Un GET puede persistir Cancelado. Entregado, Cobrado y Cancelado no se tocan. Cobrado sigue terminal (RN-17). Un pedido cancelado por este plazo no se cobra.