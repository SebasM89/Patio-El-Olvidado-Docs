CU01 Iniciar sesión
- Actor: Usuario (Admin / Empleado / Cliente) o visitante con cuenta Google
- Flujo local: email + contraseña → JWT propio
- Flujo Google: botón GIS → `id_token` → `POST /api/auth/google` → validación Google → JWT propio (misma `AuthResponse`)
  - Email nuevo + verificado → alta Cliente + fila Clientes (teléfono placeholder)
  - Email local existente + verificado → link de cuenta; conserva Rol
  - Admin/Empleado: solo link si ya existen (sin auto-alta)
- Alternativas: token inválido / email no verificado → 401; usuario inactivo → 403; Google-only no usa forgot-password con envío real

CU02 Gestionar menú
CU03 Registrar pedido
- Actor: Admin, Empleado y Cliente.
- Alta Local o ParaLlevar, con o sin cliente activo. Estados EnPreparacion → Listo → Entregado, o Cancelado según rol. El cobro completo pasa a Cobrado (RN-17). Cobrado es terminal para cocina. El Cliente ve Cobrado.
- El listado se filtra por estado, tipo, fechas y cliente (`GET /api/pedidos?clienteId=`). Staff: `clienteId` omitido lista todos; `<= 0` o id inexistente → 400; id existente sin pedidos → lista vacía. No se exige cliente activo para consultar. Rol Cliente: se ignora `clienteId` y se acota por `CreadoPorUsuarioId`.
- En `/pedidos` el personal filtra por Estado, Tipo y Cliente (Todos + clientes activos de `GET /api/clientes`), por Acción (Todos / Entregar / Cobrar / Cancelar) y por Desde / Hasta. El rol Cliente filtra Estado, Tipo, Desde y Hasta, ve Limpiar filtros y no ve Cliente ni Acción. Desde y Hasta arrancan vacíos. El día civil se mapea en America/Argentina/Buenos_Aires a UTC ISO con Z: Desde = inicio del día; Hasta inclusivo = último instante del día. Ambos vacíos no envían fechas; solo una de las dos está permitido. Hasta menor que Desde: no hay GET, aviso «Hasta debe ser mayor o igual a Desde.», tabla vacía, sin intercambiar fechas. Limpiar filtros restablece Todos, vacía las fechas, quita el aviso y recarga una vez. Los cambios aplican en tiempo real. No hay botón Filtrar. La tabla no muestra columna Cliente ni columnas cobrado/saldo.
- Acción recorta pedidos donde esa acción se puede ejecutar ahora: Entregar = Listo; Cancelar = EnPreparacion o Listo; Cobrar = Listo o Entregado y saldo pendiente mayor a 0.01; Todos = sin recorte extra. El recorte de Acción es en el front sobre el listado cargado (AND con Estado, Tipo y Cliente). `GET /api/pedidos` no suma query `accion`. El botón Cobrar de la fila se oculta si el pedido no es cobrable (Cobrado o saldo ≤ 0.01). En fila Cobrado, solo Admin ve Pagos (consulta y anulación, sin registrar pago nuevo).
CU04 Procesar pago
- Actor: Admin y Empleado. El Cliente no cobra.
- Se cobra un pedido Listo o Entregado. Cobro parcial no cambia el estado. Cobro completo persiste Cobrado en la misma transacción que pago, caja y visita (RN-05, RN-08, RN-17).
- Cobrar un pedido Cobrado: 409. Solo Admin anula. Si la anulación reabre saldo > 0.01, el pedido vuelve a Listo o Entregado. Si sigue saldado, permanece Cobrado. Anulación no resta visitas.
CU05 Gestionar clientes
- Actor: Admin (gestión en Usuarios). El Empleado no gestiona clientes en UI.
- Alta de cuenta Cliente en `/usuarios`. El alta local no auto-crea ficha `Clientes`; Google sí crea la ficha (RN-15).
- En la tabla de Usuarios, visitas e Historial solo si la fila tiene `clienteId`. Walk-ins no se listan. No hay sección «Clientes sin cuenta».
- `/clientes` redirige: Admin a `/usuarios?seccion=clientes` (filtro Rol = Cliente); Empleado u otro rol a `/dashboard`.
- Pedidos y Reservas siguen usando `GET /api/clientes` para asociar cliente. Fidelización y descuentos (RN-05) se mantienen.
CU06 Gestionar empleados
- Actor: Admin (gestión en Usuarios); Empleado (horas propias en `/mis-horas`)
- Alta de ficha: solo al crear Usuario rol Empleado o promover a Empleado en Usuarios, en la misma transacción. Nombre de ficha nueva = nombre del usuario. Al vincular una ficha existente, el nombre pasa a ser el de la cuenta; se conservan horas y fichajes. `PuestoId` de catálogo y `TarifaHora` > 0 obligatorios. Teléfono opcional.
- Promoción: si la cuenta ya tiene ficha vinculada, se reutiliza (no se pide puesto ni tarifa). Si no, puede vincular una ficha existente sin usuario (conserva horas y fichajes) o crear una nueva.
- Al cambiar de rol, la ficha sigue vinculada a la cuenta. En `/usuarios` la Ficha de una cuenta se abre para cualquier rol. Si además hay ficha de personal, el mismo diálogo muestra el bloque de personal. El bloque Personal de una ficha ligada no muestra nombre propio; el título usa el nombre de la cuenta.
- No hay pantalla Empleados. En `/usuarios`, la Ficha edita puesto (catálogo), tarifa, teléfono y activo; registra fichaje asistido, carga manual y liquidación. No hay botón Preview: al abrir y al cambiar Desde o Hasta se consultan horas, tarifa guardada y monto. Cambiar la tarifa sin Guardar ficha no altera el preview. Guardar ficha reenvía el UsuarioId actual. Si la ficha está ligada, el PUT puede traer nombre y el servidor persiste el de la cuenta. Las fichas sin cuenta se listan debajo de usuarios solo si hay filas y se editan en Ficha (Nombre editable), sin crear cuenta. `/empleados` redirige a `/usuarios`. `/mis-horas` sigue solo para rol Empleado y conserva Calcular.
- Carga manual (solo Admin): `POST /api/empleados/{id}/fichajes/manual` con fecha UTC y horas. El empleado no crea la carga; en Mis horas ve “Carga manual”.
CU07 Gestionar caja
CU08 Reservar mesa
- Actor: Admin, Empleado y Cliente.
- Alta: mesa y personas por separado; personas no supera la capacidad. No se reserva una mesa con otra Confirmada superpuesta (RN-06). Contacto de extremos no es solape. Alta con horaFin ya cumplido: 400.
- Edición `PUT /api/reservas/{id}`: solo Confirmada. Staff edita cualquiera; Cliente solo la propia y no cambia `clienteId` a otro (403). Cancelada o Finalizada: 409. Se excluye la propia reserva del solape. Mismo horario propio: 200.
- Al listar o consultar, una Confirmada vencida (ahoraLocal >= Fecha+HoraFin, hora de Buenos Aires) pasa a Finalizada; el GET puede persistir ese cambio. Cancelada vencida no se toca. Staff puede finalizar a mano una Confirmada vigente.
CU09 Consultar historial
- Actor: Cliente (`/mi-historial`); Admin desde Acciones de la tabla de Usuarios, solo si la fila tiene `clienteId` (`GET /api/clientes/{id}/historial`).
- El Empleado no consulta historial de clientes en UI.
CU10 Aplicar descuentos
CU11 Generar reportes
- Actor: Admin. Fechas en UTC.
- Pestañas Ventas, Caja y Nómina. Al entrar, Desde = 1.º UTC del mes y Hasta = hoy UTC. Día, Desde y Hasta consultan en tiempo real; no hay botón Consultar. Actualizar recarga el rango vigente.
- Limpiar filtros vacía Día, Desde, Hasta y Buscar empleado, pone Producto en Todos, deja tablas y totales vacíos, no llama a la API y muestra «Elegí un rango de fechas para consultar el reporte.» El default del mes solo aplica al entrar a `/reportes`.
- Falta Desde o Hasta: sin GET, datos vacíos, mensaje de elegir rango. Hasta menor que Desde: sin GET, aviso «Hasta debe ser mayor o igual a Desde.», datos vacíos. PDF/CSV deshabilitados sin reporte cargado o con rango inválido.
- Ventas incluye ranking por producto de pedidos Cobrado según fecha de cobro (máx. FechaPago Completado) en el rango UTC. Parcial y Anulado no entran. Importe = suma de líneas; RN-05 no se prorratea. El Select Producto (Todos por defecto, con filtro) filtra el ranking en el cliente por `productoId`; cambiar el Select no consulta de nuevo. Producto sin ventas: «Este producto no tiene ventas cobradas en el rango.» PDF/CSV exportan el rango completo.
- Nómina: «Buscar empleado» filtra líneas en el cliente; PDF/CSV exportan el rango completo.
CU12 Gestionar inventario
- Actor: Admin (alta, edición, baja, movimientos y proveedor habitual); Empleado (consulta de stock, alertas, historial y nombre del proveedor)
- Alta: la cantidad inicial es obligatoria y mayor a cero. El stock mínimo es obligatorio, mayor a cero y no puede ser mayor que la cantidad inicial. El proveedor es obligatorio; Otro es el proveedor de minorista o compra ocasional, sin datos extra. El precio de compra es obligatorio, mayor a cero y unitario en la unidad del ítem. El movimiento Alta inicial lleva el mismo ProveedorId y el mismo precio; el ítem queda con ese precio. El alta inicial no genera aviso RN-12.
- Edición: el stock mínimo sigue siendo obligatorio y mayor a cero. Si la cantidad actual es mayor a cero, el mínimo no puede ser mayor que esa cantidad; si la cantidad actual es cero, solo se exige mayor a cero. El Admin puede cambiar o limpiar el habitual. PUT trata `proveedorId` como valor nuevo (null limpia). El front reenvía el habitual, también al desactivar el ítem. Reenviar el mismo habitual inactivo se permite. El precio de compra se muestra en solo lectura y PUT no lo pisa.
- Entrada posterior: el selector sugiere el habitual si está activo; se puede cambiar o vaciar. El precio de compra es obligatorio y mayor a cero; en la misma transacción pisa el último precio del ítem. Registrar la entrada no actualiza el habitual. El servidor no copia el habitual si el body trae null. Una salida no muestra ni envía precio; si llega un valor, 400.
- Consulta: búsqueda en tiempo real por nombre, descripción, proveedor habitual o de entradas históricas. Filtros de estado, unidad y proveedor. El filtro de proveedor incluye habitual y entradas históricas. La tabla no muestra las columnas Unidad ni Alerta. Columna Cantidad actual: lo que hay ahora en stock. Columna Precio de compra: último precio unitario; null se muestra «—». Columna Proveedor: habitual, o el de la última entrada si el habitual está vacío. En el historial, Cantidad adquirida es lo que entró en ese movimiento y Precio de compra es el de esa entrada; salidas e históricos sin precio muestran «—». El Empleado ve las columnas y no muta.
- El Empleado no entra a `/usuarios` ni llama `GET /api/proveedores`. `/proveedores` redirige a `/inventario`.
CU13 Consultar notificaciones
- Actor: Admin y Empleado. El cliente no accede.
- La bandeja busca en tiempo real por título, mensaje o estado. No hay botón Filtrar.
- Un aviso propio se puede marcar como leído o como no leído. El estado Leída / No leída queda visible.
- En cualquier pantalla de Admin o Empleado hay una campana arriba a la derecha con el número de no leídas. El clic abre `/notificaciones`. El cliente no la ve.
CU14 Gestionar promociones
CU15 Ver promociones vigentes
CU16 Consultar historia del restaurante
CU17 Editar historia del restaurante
CU18 Gestionar usuarios
- Actor: Admin
- Un solo botón Nuevo usuario en el encabezado, visible con cualquier filtro de Rol. El Select de categoría lista roles de `GET /api/roles` más Proveedor solo de UI. Si elige Admin, Empleado o Cliente, el alta es `POST /api/usuarios`. Si elige Proveedor, muestra el alta de catálogo y Guardar llama `POST /api/proveedores`. Edición de nombre, email, password y rol desde la Ficha (`PUT /api/usuarios/{id}`). La Ficha de cuenta no ofrece Proveedor. Si el rol destino es Empleado y la cuenta no tiene ficha, la misma operación crea o vincula la ficha (RN-16). Si ya tiene ficha, se reutiliza y no se pide puesto ni tarifa. El cambio de rol no suelta la ficha de empleado. Si la cuenta tiene ficha, Guardar cuenta actualiza `Empleados.Nombre` al nombre de la cuenta en la misma transacción. Editar solo el email no cambia el significado del nombre. Si hay cuenta y ficha de personal, hay Guardar cuenta y Guardar ficha. Activar/desactivar login no cambia Activo de la ficha. La fila no tiene acción Editar.
- Extensión Admin/Cliente: consultar resumen de actividad (`GET /api/usuarios/{id}/resumen`), solo lectura, desde un botón Resumen dentro de la Ficha. Pedidos y reservas se atribuyen por quien los creó; cobros no se atribuyen a un usuario. Tras cambiar el rol, el bloque empleado del resumen sigue si la ficha permanece vinculada. D3 Cliente se mantiene: al salir de Cliente el bloque cliente queda null. Empleado y Proveedor no tienen Resumen.
- Extensión: toda fila del listado principal abre Ficha (CU06 si hay personal). Empleado sin ficha: error. Fichas sin cuenta se gestionan en la misma pantalla, visibles solo si hay filas; su Ficha no crea cuenta.
- Extensión: proveedores en el mismo listado, filtrables por rol Proveedor. Alta desde Nuevo usuario con categoría Proveedor; no hay botón Nuevo proveedor. Consulta, edición y baja lógica desde la Ficha (`PUT /api/proveedores/{id}`). La Ficha consulta `GET /api/proveedores/{id}/ficha` (solo Admin) y lista los productos asociados por nombre (habitual o entradas de ese proveedor), sin repetir datos de Inventario. `/proveedores` redirige a `/usuarios?seccion=proveedores`. `GET /api/proveedores` y GET by id son solo Admin.
- Extensión: cuentas Cliente en el mismo listado. Columnas Nombre, Email, Rol, Estado, Visitas y Acciones; sin Último acceso. Historial en Acciones si hay `clienteId`. `/clientes` redirige a `/usuarios?seccion=clientes`.