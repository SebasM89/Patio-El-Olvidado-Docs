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
Una reserva no puede superponerse con otra.

RN-07
Los empleados solo pueden registrar sus propias horas.

RN-08
Los pagos actualizan automáticamente la caja.

RN-09
La cantidad actual de un ítem solo cambia al registrar un movimiento, en la misma transacción. El saldo no puede quedar negativo. Los movimientos no se modifican ni se eliminan.

RN-10
Solo el administrador crea, edita y registra movimientos de inventario. El empleado consulta. El cliente no accede.

RN-11
Solo el administrador crea, edita y da de baja lógica a proveedores (Activo). El empleado consulta. El cliente no accede. Una salida de stock no lleva proveedor. Si el movimiento indica proveedor, debe existir y estar activo. El vínculo se fija al insertar el movimiento y no se modifica.

RN-12
Cuando un movimiento deja un ítem activo en alerta (saldo menor o igual al mínimo) y antes no lo estaba, se graba un aviso in-app por cada usuario con rol Admin y estado Activo, en la misma transacción. Si ya estaba en alerta, no se duplica. Una salida rechazada por saldo, el alta inicial, la edición del mínimo y una entrada que no cruza el umbral no generan aviso. Sin administradores activos el movimiento igual se registra. No hay correo, alta manual ni borrado. Admin y Empleado consultan y marcan como leídas solo las propias. El cliente no accede.

RN-13
Solo el administrador crea, edita y da de baja lógica a promociones. El cliente consulta las activas cuya vigencia incluye la fecha UTC de hoy. El empleado no accede. Una promoción no modifica el subtotal ni el total del pedido y no se combina con el descuento de RN-05. No hay cupón, código ni campaña.

RN-14
Hay una sola historia. Solo Admin edita título y texto. Admin, Empleado y Cliente autenticados consultan. No hay alta, baja ni lectura sin sesión. No es el historial de consumo (CU09 /mi-historial no se toca). El texto no modifica precios, pedidos ni promociones.

RN-15
Login con Google: auto-alta solo como Cliente (usuario + fila Clientes) cuando el email no existe. Si el email ya existe y `email_verified`, se vincula `GoogleSub` sin cambiar el Rol (sin elevación). Admin/Empleado solo por link, nunca por auto-alta. Token inválido o email no verificado → rechazo. RN-02 no aplica a fallos de Google.

RN-16
Promoción / democión de roles (solo Admin, módulo Usuarios): Auth Google nunca eleva `RolId`. Primer login Google → siempre Cliente. Admin/Empleado solo tras que un Admin cambie el rol en Usuarios. Al salir de Cliente hacia Admin|Empleado: en la misma transacción `Clientes.UsuarioId = null` y `Activo = 0` (sin hard-delete). Al pasar a Empleado no se crea stub en Empleados (alta aparte en módulo Empleados). Al salir de Empleado: `Empleados.UsuarioId = null` sin soft-delete del Empleado. Democión a Cliente: solo cambia `RolId`; no auto-crea fila Clientes. Se conserva el bloqueo del último Admin activo. Al cambiar rol se revocan los refresh tokens del usuario (igual que en desactivación).