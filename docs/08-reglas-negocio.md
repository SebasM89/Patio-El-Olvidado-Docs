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
Una reserva no puede superponerse con otra. Mesa y personas son campos separados; personas no puede superar la capacidad de la mesa. Si cambia la mesa, se revalida y no se pisa personas con la capacidad. Ocupada o ya reservada significa otra reserva Confirmada de la misma mesa y fecha con horario superpuesto. Cancelada y Finalizada no ocupan. El contacto de extremos no es solape. Alta y edición responden 409. La edición excluye la propia reserva del chequeo. Una Confirmada pasa a Finalizada cuando ahoraLocal >= Fecha+HoraFin en America/Argentina/Buenos_Aires (en Windows, Argentina Standard Time si IANA no resuelve). Cancelada no se toca. No se crea ni edita con horaFin ya cumplido. Staff puede finalizar a mano una Confirmada vigente.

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
Solo el administrador crea, edita y da de baja lógica a promociones. El cliente consulta las activas cuya vigencia incluye la fecha UTC de hoy. El empleado no accede. Una promoción no modifica el subtotal ni el total del pedido y no se combina con el descuento de RN-05. No hay cupón, código ni campaña.

RN-14
Hay una sola historia. Solo Admin edita título y texto. Admin, Empleado y Cliente autenticados consultan. No hay alta, baja ni lectura sin sesión. No es el historial de consumo (CU09 /mi-historial no se toca). El texto no modifica precios, pedidos ni promociones.

RN-15
Login con Google: auto-alta solo como Cliente (usuario + fila Clientes) cuando el email no existe. Si el email ya existe y `email_verified`, se vincula `GoogleSub` sin cambiar el Rol (sin elevación). Admin/Empleado solo por link, nunca por auto-alta. Token inválido o email no verificado → rechazo. RN-02 no aplica a fallos de Google.

RN-16
Promoción / democión de roles (solo Admin, módulo Usuarios): Auth Google nunca eleva `RolId`. Primer login Google → siempre Cliente. Admin/Empleado solo tras que un Admin cambie el rol en Usuarios. Al salir de Cliente hacia Admin|Empleado: en la misma transacción `Clientes.UsuarioId = null` y `Activo = 0` (sin hard-delete). Al crear Usuario rol Empleado o promover a Empleado: si la cuenta ya tiene ficha vinculada, se reutiliza (no se pide puesto ni tarifa); si no, la misma transacción crea la ficha vinculada o vincula una ficha existente sin usuario. `PuestoId` debe existir en Puestos. `TarifaHora` > 0. No hay alta de fichas fuera de Usuarios. Las fichas sin usuario se gestionan en Usuarios (sección Fichas sin cuenta, visible si hay filas, y panel Ficha). En el listado de Usuarios la Ficha es el único punto de edición de cuenta, ficha de personal y proveedor; la fila no tiene acción Editar. Al cambiar de rol, la ficha de empleado sigue vinculada: `Empleados.UsuarioId` no se pone en null (sin soft-delete del Empleado). `Empleados.UsuarioId` puede apuntar a un Usuario de cualquier rol. Guardar la Ficha reenvía el `UsuarioId` actual; no se desvincula una ficha ya ligada. Si hay ficha ligada, `Empleados.Nombre` es `Usuarios.Nombre`: Guardar cuenta lo reescribe en la misma transacción; Guardar ficha ignora un nombre distinto y persiste el de la cuenta. Al vincular una ficha existente, el nombre pasa a ser el de la cuenta. Las fichas sin cuenta conservan `Nombre` editable. GET no escribe. Democión a Cliente: solo cambia `RolId`; no auto-crea fila Clientes. Se conserva el bloqueo del último Admin activo. Al cambiar rol se revocan los refresh tokens del usuario (igual que en desactivación). `/mis-horas` y `/api/empleados/me*` siguen solo para rol Empleado.

RN-17
Al cobro completo (suma Completado + 0.01 >= Total) el pedido pasa a Cobrado. Cobro parcial no cambia el estado. Cobrado es terminal para cocina: no se edita, no se cancela, no se cobra de nuevo. Solo Admin anula pagos. Si la anulación deja saldo > 0.01, el pedido vuelve a Listo o Entregado según EstadoAntesDeCobrado. RN-05 y RN-08 se mantienen; anulación no resta visitas. `PATCH /estado` no acepta Cobrado. PATCH o PUT sobre un pedido Cobrado responden 409. Un pedido Listo saldado ya es Cobrado y no se marca Entregado.

RN-18
El precio de compra es de Inventario, unitario en la unidad del ítem y distinto del precio de venta de Menú. En el alta es obligatorio y mayor a cero; el movimiento Alta inicial lo guarda y el ítem queda con ese precio. Cada Entrada posterior exige precio mayor a cero y, en la misma transacción, pisa StockItems.PrecioCompra. Una Salida no lleva precio; si llega un valor responde 400 y no cambia el precio del ítem. El precio del ítem no se edita a mano. Los movimientos son inmutables (RN-09). Ítems y movimientos previos pueden tener precio null. Admin registra; Empleado consulta; Cliente no accede.

RN-19
Un pedido Local se asocia a una mesa del catálogo (`GET /api/mesas`, números 1–4). Un pedido ParaLlevar no tiene mesa. El legado Local puede tener `MesaId` null; no hay backfill. Alta y edición Local sin `mesaId` o `mesaId` ≤ 0 → 400. `mesaId` inexistente → 400. ParaLlevar persiste `MesaId` null aunque el body traiga mesa. Local→ParaLlevar limpia la mesa; ParaLlevar→Local exige mesa. Edición solo en EnPreparacion (RN-04). Varios pedidos Local pueden compartir la misma mesa: no se ocupa ni se bloquea. No cruza RN-06.