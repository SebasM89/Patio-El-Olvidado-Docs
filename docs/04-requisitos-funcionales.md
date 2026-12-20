# RF-01 Autenticación
- Login con email y contraseña
- Login con Google (Sign in with Google / Gmail): el front obtiene `id_token` vía Google Identity Services; la API valida el token y emite el mismo JWT propio que el login local
- Recuperación por email
- Bloqueo tras 3 intentos (solo login con contraseña; no aplica a fallos de Google)

# RF-02 Gestión de Menú
- Crear producto
- Modificar producto
- Eliminar producto
- Buscar producto
- Filtrar producto

# RF-03 Pedidos
- Pedido Local (asociado a una mesa del catálogo `GET /api/mesas`, números 1–4; no es número libre)
- Pedido Para Llevar (sin mesa)
- Estados del pedido: EnPreparacion, Listo, Entregado, Cobrado y Cancelado. El cobro completo (RN-17) pasa el pedido a Cobrado. Cobrado es terminal para cocina: no se edita, no se cancela y no se cobra de nuevo. `PATCH /api/pedidos/{id}/estado` no acepta Cobrado.
- Modificaciones en preparación
- Listado filtrable por estado, tipo, fechas, cliente y producto. En la UI el filtro es en tiempo real, sin botón Filtrar. Los campos Desde y Hasta (`type=date`) y sus horas opcionales (`type=time`) arrancan vacíos. El instante civil se interpreta en America/Argentina/Buenos_Aires (no UTC de Reportes): Desde fecha sin hora envía el inicio de D 00:00:00.000 BA en UTC ISO con Z; Desde fecha+hora HH:mm envía ese instante BA HH:mm:00.000; Hasta fecha sin hora inclusivo envía el último instante de H 23:59:59.999 BA; Hasta fecha+hora HH:mm envía el fin de ese minuto BA HH:mm:59.999. Ambos vacíos no envían `desde`/`hasta`. Solo Desde o solo Hasta está permitido. Hora sin fecha: no se llama `GET /api/pedidos`, se avisa «Indicá la fecha si completás la hora.» y la tabla queda vacía. Al vaciar la fecha se vacía su hora. Si el instante Hasta es menor que Desde, no se llama `GET /api/pedidos`, se avisa «Hasta debe ser mayor o igual a Desde.» y la tabla queda vacía, sin intercambiar. El mismo minuto en ambos extremos es válido. El Select Producto (Todos por defecto, con filtro de texto) usa `GET /api/productos?soloActivos=false`; un inactivo se muestra «Nombre (inactivo)». El alta sigue pidiendo solo activos. `GET /api/pedidos?productoId=` incluye el pedido si alguna línea tiene ese producto y no oculta las demás líneas. `productoId` omitido = sin recorte; `<= 0` o inexistente → 400; inactivo existente → 200; sin coincidencias → 200 vacío. El rol Cliente aplica `productoId` acotado a sus pedidos. Si falla el catálogo, el Select queda en Todos, hay aviso y el listado sigue usable. Junto a Limpiar hay un botón de orden: por defecto más recientes primero (`FechaCreacion` DESC, `Id` DESC). La etiqueta es «Más antiguos primero» si el orden es recientes y «Más recientes primero» si es antiguos. Query `orden=recientes|antiguos`; omitido = recientes; otro valor → 400 «orden debe ser recientes o antiguos.» `antiguos` ordena `FechaCreacion` ASC, `Id` ASC. El botón «Limpiar filtros» (visible para Admin, Empleado y Cliente) restablece estado, tipo, cliente, acción y producto a Todos, vacía Desde, Hasta y las horas, vuelve el orden a recientes, quita el aviso y recarga una sola vez. El personal puede elegir un cliente existente; el rol Cliente no usa ese filtro ni ve Acción, pero sí ve Producto, Desde, Hasta, horas, el botón de orden y Limpiar filtros. El filtro Estado incluye Cobrado (etiqueta «Cobrado»). El Cliente ve Cobrado y no cobra.
- El personal (Admin y Empleado) filtra también por Acción: Todos, Entregar, Cobrar o Cancelar. Entregar lista pedidos Listo; Cancelar lista EnPreparacion o Listo; Cobrar lista Listo o Entregado con saldo pendiente mayor a 0.01. El filtro Acción se aplica en el front sobre el listado ya filtrado y ordenado y se combina con Estado, Tipo, Cliente, Producto y fechas. `GET /api/pedidos` no recibe query `accion`. El botón Cobrar de la fila se oculta si el pedido no es cobrable (Cobrado o saldo menor o igual a 0.01). En una fila Cobrado, solo Admin ve Pagos: abre el mismo diálogo en consulta y anulación, sin registrar un pago nuevo. El Empleado no anula. El listado y el detalle exponen `montoCobrado` (suma de pagos Completado; Anulado no suma) y `saldo` (máx. 0, Total − montoCobrado). La tabla no muestra columnas cobrado ni saldo. `estadoAntesDeCobrado` no va en `PedidoDto` ni en la UI.
- La tabla de `/pedidos` muestra la columna **Pedido** (no «Líneas»). Local con mesa: primera línea `Mesa {mesaNumero}` y debajo `cantidad × producto`. Local sin mesa (legado): `Sin mesa` y las líneas. ParaLlevar: solo las líneas. `PedidoDto` expone `mesaId` y `mesaNumero` (null si no hay mesa).
- Alta y edición: el campo Mesa (Select del catálogo) aparece solo si el tipo es Local. Local nuevo exige mesa. ParaLlevar oculta el campo y no envía `mesaId`. Edición solo en EnPreparacion (RN-04). Local exige mesa; ParaLlevar limpia mesa; Local→ParaLlevar limpia; ParaLlevar→Local exige mesa. El Cliente ve la mesa en el listado y, si crea Local, elige mesa. `GET /api/mesas` autoriza Cliente. No se ocupa ni bloquea la mesa: varios Local pueden compartir mesa. No cruza RN-06. `/mi-historial` no se toca.

# RF-04 Pagos
- Efectivo
- Tarjeta
- Transferencia
- División de cuenta
- El cobro completo (suma Completado + 0.01 ≥ Total) persiste el pedido en Cobrado. Un cobro parcial no cambia el estado. Cobrar un pedido Cobrado responde 409. Solo Admin anula pagos. Si la anulación deja saldo mayor a 0.01, el pedido vuelve a Listo o Entregado según el snapshot interno. Si el saldo sigue cubierto, permanece Cobrado. La anulación no resta visitas.

# RF-05 Clientes
- El registro de cuenta Cliente se hace en Usuarios (RF-12). No hay pantalla propia de clientes.
- Visitas e historial de consumo de una cuenta con ficha vinculada se consultan en la tabla de Usuarios.
- Fidelización
- Descuentos automáticos
- `/clientes` redirige: Admin a `/usuarios?seccion=clientes`, Empleado u otro rol a `/dashboard`. El Empleado no gestiona clientes en la UI. Pedidos y Reservas siguen usando `GET /api/clientes`. El Cliente consulta su historial en `/mi-historial`.

# RF-06 Empleados
- El alta de ficha se hace solo desde Usuarios (crear usuario rol Empleado o promover a Empleado). No hay pantalla Empleados ni alta de ficha suelta.
- Puesto es clasificación de catálogo (`Puestos`); no hay texto libre ni ABM de puestos.
- Consulta y edición de fichas existentes desde Usuarios (Ficha), también si la cuenta ya no es Empleado. Incluye fichas sin cuenta. Vincular ficha existente solo al crear o promover a Empleado cuando la cuenta no tiene ficha. Al cambiar de rol la ficha sigue asociada a la cuenta. Si la cuenta tiene ficha de personal, la misma Ficha muestra el bloque de cuenta y el de personal, con Guardar cuenta y Guardar ficha por separado. El nombre de una ficha ligada es el de la cuenta; el bloque Personal no muestra un nombre propio. Las fichas sin cuenta conservan el campo Nombre editable.
- Registro de horas
- Carga manual de horas (solo Admin): fecha y cantidad cuando no hubo fichaje de reloj
- Liquidaciones
- Tarifas
- `/empleados` redirige a `/usuarios` (Admin). `/mis-horas` y Reportes → Nómina se conservan. `/mis-horas` y `/api/empleados/me*` siguen solo para rol Empleado.

# RF-07 Caja
- Resumen diario
- Exportación PDF
- Exportación CSV

# RF-08 Inventario
- Alta de ítem. La cantidad inicial es obligatoria y mayor a cero, y queda como entrada. El stock mínimo es obligatorio, mayor a cero y no puede ser mayor que la cantidad inicial. El proveedor es obligatorio; la opción Otro cubre un minorista o una compra ocasional, sin datos extra. El precio de compra es obligatorio, mayor a cero y unitario en la unidad del ítem; el movimiento Alta inicial lo guarda y el ítem queda con ese precio.
- Consulta, búsqueda en tiempo real y filtros (activo, unidad, proveedor). El filtro de proveedor lista los nombres asociados al inventario y muestra ítems con ese habitual o con alguna entrada de ese proveedor. La tabla no muestra las columnas Unidad ni Alerta. La tabla muestra Precio de compra; null se muestra «—». La búsqueda matchea nombre, descripción, proveedor habitual y proveedores de entradas históricas. Admin y Empleado ven el nombre del proveedor habitual y el precio de compra; si el habitual está inactivo, se marca «(inactivo)». Si no hay habitual y hay una entrada con proveedor, se muestra el de la última entrada con «(última entrada)».
- Actualización de datos sin cambiar cantidad, unidad ni precio de compra. El stock mínimo sigue siendo obligatorio y mayor a cero. Si la cantidad actual es mayor a cero, el mínimo no puede ser mayor que esa cantidad. El Admin puede cambiar o limpiar el proveedor habitual al editar. El precio de compra no se edita a mano.
- Baja lógica
- Entradas y salidas de stock. Cada entrada exige precio de compra mayor a cero y, en la misma transacción, pisa el último precio del ítem. Una salida no lleva precio y no cambia el precio del ítem.
- Reposición: entrada de stock con proveedor opcional y precio de compra obligatorio. El selector sugiere el habitual si está activo; se puede cambiar o vaciar. Registrar la entrada no actualiza el habitual. El historial muestra el precio de cada entrada; salidas e históricos sin precio muestran «—».
- Alertas cuando la cantidad actual es menor o igual al mínimo
- El catálogo de proveedores se gestiona en Usuarios (RF-12 / RN-11), en la misma lista, con filtro de rol Proveedor. `/proveedores` redirige: Admin a `/usuarios?seccion=proveedores`, Empleado a `/inventario`.

# RF-09 Notificaciones
- Bandeja in-app de avisos de stock en alerta
- Consulta de las propias y conteo de no leídas
- Campana fija arriba a la derecha en todas las pantallas de Admin y Empleado, con el conteo de no leídas en tiempo real; al hacer clic abre la bandeja
- Búsqueda en tiempo real por título, mensaje o estado, sin botón Filtrar
- Marcar un aviso propio como leído o como no leído; el estado se muestra en la bandeja

# RF-10 Promociones
- Catálogo de avisos con vigencia
- Alta, edición y baja lógica (administrador)
- Consulta de activas vigentes (cliente)

# RF-11 Historia del restaurante
- Consulta de la única historia (administrador, empleado y cliente autenticados)
- Edición de título y texto (solo administrador)

# RF-12 Usuarios
- Consulta de resumen de actividad de una cuenta Admin o Cliente (solo administrador, solo lectura). El Resumen se abre desde la Ficha, no desde la fila. El bloque Pedidos cuenta EnPreparacion, Listo, Entregado, Cobrado y Cancelado; la suma de esos recuentos es el total. Los recientes pueden mostrar Cobrado.
- Toda fila del listado principal (Admin, Empleado, Cliente y Proveedor) tiene Ficha y Activar/Desactivar. No hay acción Editar en la fila. Correo, contraseña, rol y demás datos de cuenta se modifican en la Ficha. Si el rol es Empleado y no hay ficha, se muestra error y no se abre una Ficha vacía.
- Sección Fichas sin cuenta debajo del listado de usuarios, solo si hay filas (o query `fichas=sin-cuenta`). Esas filas tienen solo Ficha.
- Un solo listado con cuentas y proveedores. El filtro Rol incluye Admin, Empleado, Cliente y Proveedor. Un solo botón de alta en el encabezado: Nuevo usuario, visible para Admin con cualquier filtro de Rol, también Proveedor. El Select de categoría lista Admin, Empleado y Cliente (`GET /api/roles`) y Proveedor como opción solo de UI. Proveedor no se inserta en Roles, no viaja como RolId y no entra en `GET /api/roles`. Si el filtro Rol es Proveedor, el diálogo abre con Proveedor elegido. Alta de proveedor: nombre, contacto, teléfono, email opcional, notas y activo; Guardar llama `POST /api/proveedores`. El nombre sigue las reglas del catálogo (obligatorio, máx. 100, único), no las de nombre de usuario. No se pide contraseña. Edición y baja lógica del catálogo desde la Ficha (solo administrador). La Ficha de cuenta sigue listando solo roles de login; no se convierte una cuenta en proveedor. Query `?seccion=proveedores` aplica el filtro Proveedor. Query `?seccion=clientes` aplica el filtro Cliente. El Empleado no entra a `/usuarios`.
- En la Ficha de personal (cuenta con ficha embebida o ficha sin cuenta) no hay botón Preview. Al abrir se calcula el período por defecto (día 1 del mes → hoy). Al cambiar Desde o Hasta, horas, tarifa y monto se actualizan solos. Preview y Generar usan la tarifa guardada.
- La tabla de Usuarios muestra Nombre, Email, Rol, Estado, Visitas y Acciones. No muestra Último acceso (sigue en la Ficha y en el Resumen). Visitas e Historial solo si la fila tiene `clienteId`. Filas sin ficha: visitas «—» y sin Historial. Los walk-ins (`Clientes.UsuarioId` null) no se listan. `GET /api/usuarios` expone `clienteId` y `visitas` (null si no hay ficha vinculada, aunque esté inactiva si sigue vinculada).
- La Ficha de proveedor (`GET /api/proveedores/{id}/ficha`, solo Admin) muestra el catálogo editable y, en solo lectura, la lista de productos asociados por nombre (habitual o con al menos una entrada de ese proveedor). No repite cantidad actual, unidad, historial ni otros datos de Inventario. `GET /api/proveedores/{id}` sigue siendo el catálogo.

# RF Reservas
- Alta con mesa y cantidad de personas en campos separados. Personas no puede superar la capacidad de la mesa. Si cambia la mesa, se revalida la capacidad y no se pisa personas con esa capacidad.
- No se puede reservar una mesa ocupada o ya reservada: otra reserva Confirmada de la misma mesa y fecha con horario superpuesto (RN-06). Cancelada y Finalizada no ocupan. El contacto de extremos no es solape. Alta y edición responden 409.
- Edición `PUT /api/reservas/{id}` de una reserva Confirmada. Staff edita cualquier Confirmada (`mesaId`, `fecha`, `horaInicio`, `horaFin`, `personas`, `clienteId`). El Cliente edita solo la propia Confirmada y no puede cambiar `clienteId` a otro (403). Cancelada o Finalizada: 409. El chequeo de solape excluye la propia reserva; reenviar el mismo horario propio responde 200. El body `UpdateReservaRequest` usa las mismas validaciones que el alta.
- La reserva Confirmada pasa a Finalizada sola cuando `ahoraLocal >= Fecha+HoraFin` en America/Argentina/Buenos_Aires (en Windows, Argentina Standard Time si IANA no resuelve). Cancelada no se toca. El barrido corre al listar, consultar, y antes de crear, editar o cambiar estado. Un GET puede persistir Finalizada. Alta o edición con horaFin ya cumplido: 400. Staff puede finalizar a mano una Confirmada vigente.
- En `/reservas`, Mesa y Personas siguen separados. El diálogo de alta se reutiliza para edición. El botón Editar aparece solo en Confirmada. Tras guardar se recarga la agenda y se muestra el 409 si la mesa está ocupada.

# Reportes
- Consulta de ventas, caja por rango y nómina (solo administrador). Las fechas se interpretan en UTC.
- Al entrar a `/reportes`, Desde es el día 1 del mes UTC y Hasta es hoy UTC. El botón «Limpiar filtros» vacía Desde, Hasta, Día y Buscar empleado, pone Producto en Todos, pone los reportes en vacío (sin tablas ni totales) y no llama a la API. Las fechas no vuelven al default del mes. El mensaje es «Elegí un rango de fechas para consultar el reporte.»
- Campo «Día (UTC)»: al elegirlo, Desde = Hasta = Día y se consulta. Si Desde y Hasta quedan iguales, Día se sincroniza. Si Desde ≠ Hasta, Día se vacía. Día vacío no borra el rango. Al cambiar Día, Desde o Hasta se consulta solo. No hay botón Consultar. Se mantiene Actualizar. Si falta Desde o Hasta, no hay GET, los datos quedan vacíos y se pide elegir rango. Si Hasta es menor que Desde, no hay GET, se avisa «Hasta debe ser mayor o igual a Desde.» y los datos quedan vacíos. Un contador de secuencia ignora respuestas viejas. PDF y CSV quedan deshabilitados si no hay reporte cargado o el rango es inválido.
- En Ventas, `GET /api/reportes/ventas` y los exports PDF/CSV incluyen `productos[]` con ranking, productoId, nombre, cantidadVendida e importeLineas. Orden: cantidadVendida descendente, nombre ascendente. Ranking 1..n. Universo: pedidos Cobrado cuya fecha de cobro (máximo FechaPago de pagos Completado) cae en el rango UTC [desde 00:00, hasta+1 00:00). Un cobro parcial no entra. Un pago Anulado no cuenta. Si el pedido deja de estar Cobrado, sale del ranking. El importe es la suma Cantidad × PrecioUnitario; la UI aclara que puede no coincidir con el total cobrado porque RN-05 no se prorratea. Se incluyen productos inactivos si tuvieron ventas cobradas. No se persiste FechaCobro. El ranking no se filtra por FechaCreacion ni por Caja.Fecha.
- En Ventas, el Select «Producto» lista el catálogo (`GET /api/productos` con `soloActivos: false`) más la opción Todos (default). El Select tiene filtro. Los inactivos se muestran `Nombre (inactivo)`. Si el ranking trae un `productoId` ausente del catálogo, se agrega esa opción con el nombre del ranking. El filtro es en el cliente por `productoId`, no por texto. Cambiar el Select no dispara GET de ventas. Cambiar fechas reaplica el producto elegido. Actualizar recarga rango y catálogo y mantiene el producto elegido. Los totales del bloque ranking se calculan sobre las filas visibles. La columna `#` conserva el ranking original. No altera los totales por método ni la tabla diaria. Producto sin ventas en el rango: «Este producto no tiene ventas cobradas en el rango.» y totales 0. Todos y ranking vacío: «Sin productos cobrados en el rango.» Si falla el catálogo, el Select queda solo con Todos, hay aviso y el ranking sin filtro sigue usable. El Select no aparece en Caja ni Nómina. PDF y CSV exportan el ranking completo del rango; si Producto no es Todos, la vista avisa: «PDF y CSV exportan el rango completo, no el filtro de producto.»
- En Nómina, el campo «Buscar empleado» filtra en el cliente por `empleadoNombre` (trim, coincidencia parcial, case-insensitive). Vacío o solo espacios muestra todas las líneas del rango. Los totales de Horas y Monto se recalculan sobre las filas visibles. PDF y CSV exportan el rango completo; si hay texto de búsqueda, la vista avisa que la exportación no aplica el filtro de empleado.