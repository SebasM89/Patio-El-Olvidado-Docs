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
- Pedido Local
- Pedido Para Llevar
- Estados del pedido
- Modificaciones en preparación

# RF-04 Pagos
- Efectivo
- Tarjeta
- Transferencia
- División de cuenta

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
- Alta de ítem. La cantidad inicial es obligatoria y mayor a cero, y queda como entrada. El stock mínimo es obligatorio, mayor a cero y no puede ser mayor que la cantidad inicial. El proveedor es obligatorio; la opción Otro cubre un minorista o una compra ocasional, sin datos extra.
- Consulta, búsqueda en tiempo real y filtros (activo, unidad, proveedor). El filtro de proveedor lista los nombres asociados al inventario y muestra ítems con ese habitual o con alguna entrada de ese proveedor. La tabla no muestra las columnas Unidad ni Alerta. La búsqueda matchea nombre, descripción, proveedor habitual y proveedores de entradas históricas. Admin y Empleado ven el nombre del proveedor habitual; si está inactivo, se marca «(inactivo)». Si no hay habitual y hay una entrada con proveedor, se muestra el de la última entrada con «(última entrada)».
- Actualización de datos sin cambiar cantidad ni unidad. El stock mínimo sigue siendo obligatorio y mayor a cero. Si la cantidad actual es mayor a cero, el mínimo no puede ser mayor que esa cantidad. El Admin puede cambiar o limpiar el proveedor habitual al editar.
- Baja lógica
- Entradas y salidas de stock
- Reposición: entrada de stock con proveedor opcional. El selector sugiere el habitual si está activo; se puede cambiar o vaciar. Registrar la entrada no actualiza el habitual.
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
- Consulta de resumen de actividad de una cuenta Admin o Cliente (solo administrador, solo lectura). El Resumen se abre desde la Ficha, no desde la fila.
- Toda fila del listado principal (Admin, Empleado, Cliente y Proveedor) tiene Ficha y Activar/Desactivar. No hay acción Editar en la fila. Correo, contraseña, rol y demás datos de cuenta se modifican en la Ficha. Si el rol es Empleado y no hay ficha, se muestra error y no se abre una Ficha vacía.
- Sección Fichas sin cuenta debajo del listado de usuarios, solo si hay filas (o query `fichas=sin-cuenta`). Esas filas tienen solo Ficha.
- Un solo listado con cuentas y proveedores. El filtro Rol incluye Admin, Empleado, Cliente y Proveedor. Alta en el encabezado (Nuevo usuario / Nuevo proveedor); edición y baja lógica del catálogo desde la Ficha (solo administrador). Query `?seccion=proveedores` aplica el filtro Proveedor. Query `?seccion=clientes` aplica el filtro Cliente. El Empleado no entra a `/usuarios`.
- La tabla de Usuarios muestra Nombre, Email, Rol, Estado, Visitas y Acciones. No muestra Último acceso (sigue en la Ficha y en el Resumen). Visitas e Historial solo si la fila tiene `clienteId`. Filas sin ficha: visitas «—» y sin Historial. Los walk-ins (`Clientes.UsuarioId` null) no se listan. `GET /api/usuarios` expone `clienteId` y `visitas` (null si no hay ficha vinculada, aunque esté inactiva si sigue vinculada).
- La Ficha de proveedor (`GET /api/proveedores/{id}/ficha`, solo Admin) muestra el catálogo editable y, en solo lectura, la lista de productos asociados por nombre (habitual o con al menos una entrada de ese proveedor). No repite cantidad actual, unidad, historial ni otros datos de Inventario. `GET /api/proveedores/{id}` sigue siendo el catálogo.

# Reportes
- Consulta de ventas, caja por rango y nómina (solo administrador)
- En Nómina, el campo «Buscar empleado» filtra en el cliente por `empleadoNombre` (trim, coincidencia parcial, case-insensitive). Vacío o solo espacios muestra todas las líneas del rango. Los totales de Horas y Monto se recalculan sobre las filas visibles. PDF y CSV exportan el rango completo; si hay texto de búsqueda, la vista avisa que la exportación no aplica el filtro de empleado.