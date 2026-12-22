# Plan integral de pruebas — Patio El Olvidado

## Alcance y uso

Este plan cubre los datos de entrada, las operaciones disponibles, las reglas de negocio, la autorización, los procesos completos y la consistencia de los datos del MVP. Se aplica a la versión concreta que se publique en DEV y se repite en PRE sobre la versión candidata. Todos los casos comienzan **pendientes**. Un casillero se marca solo después de guardar resultado y evidencia.

Para cada caso registrar ID, versión/commit, ambiente, fecha, rol, precondiciones, datos ingresados, pasos, respuesta de interfaz y API, resultado en SQL Server, esperado, obtenido, evidencia y defecto asociado. Estados: Pendiente, Pasó, Falló, Bloqueado. Ante un rechazo confirmar que la operación no dejó cambios parciales. En alta y edición comprobar el dato después de recargar, consultar por API y volver a abrir el formulario.

Las longitudes y precisiones son las del esquema y los validadores actuales. Los requisitos del producto se consultan en `00-overview.md`, `02-alcance.md`, `04-requisitos-funcionales.md`, `05-requisitos-no-funcionales.md`, `07-entidades.md`, `08-reglas-negocio.md`, `09-casos-de-uso.md` y `10-flujos.md`. Si un resultado no está definido allí, registrar el comportamiento observado y elevar la definición antes de declararlo aprobado. No se requieren funciones fuera del MVP.

## 1. Baterías de entrada para todos los tipos

Aplicar cada fila a **todos** los campos identificados con ese código en las secciones 2–11. Ejecutar casos independientes cambiando un campo por vez y repetir los cruces de campos indicados. Probar en interfaz y directamente en la API cuando exista un endpoint.

| Código | Casos individuales y comprobación |
| --- | --- |
| TXT-R, texto obligatorio | Valor permitido; ausente; `null`; vacío; solo espacios; espacios externos; caracteres acentuados y especiales; saltos de línea; número, booleano, objeto y lista como tipo JSON; longitud máxima menos uno, máxima y máxima más uno; cadena extensa. Comparar el valor persistido con el ingresado. |
| TXT-O, texto opcional | Valor permitido; ausente; `null`; vacío; solo espacios; sustituir y borrar un valor anterior; tipos JSON incorrectos; tres límites de longitud. Comprobar en edición qué estados borran o conservan el dato. |
| EMAIL-R / EMAIL-O | TXT-R u TXT-O; dirección bien formada, mal formada, incompleta y con espacios internos/externos; mayúsculas/minúsculas; longitud límite; duplicado exacto y por diferencias de capitalización cuando se exige unicidad. |
| SECRETO | Ausente; `null`; vacío; espacios; un carácter por debajo del mínimo, mínimo y mayor; correcto, incorrecto, vencido, revocado y utilizado cuando proceda. Comprobar el estado de sesión y contraseña después del rechazo. |
| ENTERO+ | Ausente; `null`; cero; negativo; entero positivo; fracción; texto numérico y no numérico; booleano; fuera del rango de `int`. Verificar ausencia de coerción y de redondeos. |
| DINERO | Ausente; `null`; cero; negativo; positivo; uno, dos y más de dos decimales; límite y exceso de `DECIMAL(10,2)`; número como texto; separadores de miles y decimales en la interfaz. Comparar importe enviado, respuesta, valor persistido y cálculo derivado. |
| STOCK | Ausente; `null`; cero; negativo; positivo; uno a tres decimales, más de tres; límite y exceso de `DECIMAL(12,3)`; tipo incorrecto. Comparar cantidad registrada y cantidad actual resultante. |
| BOOL | `true`, `false`, ausente, `null`, texto y números; editar otro campo omitiendo el booleano; comprobar el estado después de recargar. |
| FECHA | Válida; ausente; `null`; formato incorrecto; día/mes imposible; año bisiesto; primer/último día del mes y del año; límites antes, durante y después del período. Comparar fecha de interfaz, API y base; comprobar zona horaria donde aplique. |
| HORA | Válida; ausente; `null`; formato inválido; hora/minuto fuera de rango; medianoche; inicio anterior, igual y posterior al fin; extremos coincidentes entre intervalos. |
| FK | ENTERO+; ID existente, inexistente, inactivo, de rol equivocado, de otra persona y ya vinculado si hay unicidad. Comprobar la relación persistida y el permiso del usuario actual. |
| ENUM | Todos los valores del catálogo; ausente; `null`; vacío; desconocido; número; cambio de capitalización; espacios externos. Comprobar texto guardado y manejo del error. |
| LISTA | Ausente; `null`; vacía; una fila; varias; elemento `null`; tipo incorrecto; mezcla de filas válidas e inválidas; repetidos; volumen grande. El rechazo de una fila debe impedir la escritura parcial. |
| FILTRO | Ausente; vacío; válido con y sin coincidencias; inválido; combinación de filtros; valores de límite; comprobar que el resultado corresponde al conjunto filtrado. |
| DERIVADO | Intentar enviarlo en JSON; comprobar valor inicial; operación que debe alterarlo; reintento; operación rechazada; concurrencia; verificar que solo el servidor lo produce y mantiene consistente. |

En todos los casos de error, comprobar mensaje comprensible y ausencia de error 500 causado por entrada inválida. Registrar el código HTTP obtenido. No dar por definida una regla de formato adicional cuando documentación y validador no la especifican.

## 2. Autenticación, cuentas y roles — CU01, RN-01, RN-02

### Datos de entrada

- [ ] AUT-01 Login: email EMAIL-R y contraseña SECRETO, mínimo de entrada de 6 caracteres. Separar error de formato, credenciales incorrectas y cuenta inexistente.
- [ ] AUT-02 Alta de usuario: `Nombre` TXT-R 100, `Email` EMAIL-R 150 y único, `Password` SECRETO mínimo 8, `RolId` FK obligatorio. Comprobar que el rol es el seleccionado. Si el rol es Empleado: `PuestoId` FK obligatorio, `TarifaHora` DINERO mayor que cero, `Telefono` TXT-O 30, `EmpleadoId` FK opcional de ficha sin usuario. Alta incompleta no debe crear usuario. Admin/Cliente con datos de ficha → 400. En UI, Nuevo usuario abre el Select de categoría con Admin, Empleado, Cliente y Proveedor. Proveedor no viaja como RolId ni entra en `GET /api/roles`. Si se elige Proveedor, no se piden email/contraseña de login, puesto, tarifa ni ficha; Guardar llama `POST /api/proveedores`. El nombre de proveedor no usa las reglas de 4 letras sin números.
- [ ] AUT-03 Edición de usuario desde la Ficha (no hay lápiz ni diálogo «Editar usuario» en la fila): repetir nombre, email, rol y contraseña opcional. Omitir, vaciar y reemplazar contraseña por separado; comprobar qué contraseña permite entrar. Estado y último acceso solo lectura en la Ficha. La tabla de `/usuarios` no muestra Último acceso; las columnas son Nombre, Email, Rol, Estado, Visitas y Acciones. Al promover a Empleado sin ficha exigir puesto y tarifa; se puede vincular ficha sin usuario. Tras promover y crear o vincular ficha, el mismo diálogo muestra el bloque de personal. Si la cuenta ya tiene ficha (aunque el rol no sea Empleado), re-promover no pide puesto/tarifa. El cambio de rol no desvincula `Empleados.UsuarioId`. Si la cuenta tiene ficha, editar el nombre de la cuenta actualiza `Empleados.Nombre` en el mismo Guardar cuenta; editar solo email no cambia el significado del nombre. El bloque Personal no muestra «Nombre de ficha». Puesto y tarifa se editan en el bloque de personal con Guardar ficha. Activar/desactivar login no cambia Activo de la ficha.
- [ ] AUT-04 Cambio de estado: `Activo` e `Inactivo` ENUM; ausente, vacío y valor no administrable. Comprobar persistencia y acceso posterior.
- [ ] AUT-05 Recuperación: email EMAIL-R, token SECRETO y nueva contraseña SECRETO mínimo 8; comprobar valor de la cuenta después de cada rechazo.
- [ ] AUT-06 Renovación y cierre: refresh token SECRETO; activo, inválido, vencido, revocado y reutilizado.
- [ ] AUT-07 Filtros de usuarios: texto, rol y estado FILTRO; comprobar listado, ficha individual y catálogo de roles. El botón Nuevo usuario permanece visible con cualquier filtro de Rol, también Proveedor. Si el filtro es Proveedor, el diálogo abre con Proveedor elegido. No hay botón Nuevo proveedor.

### Procesos y seguridad

- [ ] AUT-08 Tres fallos consecutivos bloquean la cuenta durante 30 segundos; probar el instante anterior y posterior al desbloqueo y el reinicio del contador tras login correcto.
- [ ] AUT-09 Probar cuenta inactiva, sesión vencida, token alterado, ausencia de token y acceso durante una sesión abierta tras cambiar el estado del usuario.
- [ ] AUT-10 Renovar sesión, cerrar sesión y volver a utilizar el token anterior; restablecer contraseña y probar token de recuperación vencido y consumido.
- [ ] AUT-11 En cada ruta y endpoint protegido, probar Admin, Empleado, Cliente y anónimo; también escribir la URL directamente y enviar la solicitud por API.
- [ ] AUT-12 Probar duplicidad de correo en alta y edición, incluido el propio correo al editar; verificar que un conflicto no crea ni cambia cuentas.
- [ ] AUT-13 En PRE comprobar entrega real del correo de recuperación y que ningún token o hash se expone en respuestas al usuario.
- [ ] AUT-14 Resumen de actividad por usuario (`GET /api/usuarios/{id}/resumen`): Admin 200 con todos los bloques; Empleado y Cliente 403; anónimo 401; id inexistente 404. Pedidos y reservas se atribuyen por `CreadoPorUsuarioId` (no por `ClienteId`). Tras desvincular ficha Cliente (D3/RN-16) el bloque cliente queda null y los pedidos creados por la cuenta siguen contando. Tras cambiar el rol de un Empleado, el bloque empleado sigue porque `UsuarioId` se conserva. Los cobros no se atribuyen. En UI `/usuarios`, toda fila del listado principal tiene Ficha y Activar/Desactivar; no hay Editar ni Resumen en la fila. Resumen está dentro de la Ficha solo si el rol actual es Admin o Cliente. Empleado, Proveedor y fichas sin cuenta no tienen Resumen. Si rol Empleado y no hay ficha, error y no abrir Ficha vacía. El Resumen sigue mostrando último acceso. `GET /api/usuarios` y GET by id exponen `clienteId` y `visitas`: con ficha vinculada (aunque inactiva) van los valores; sin ficha o tras desvincular, null.

## 3. Clientes e historial — CU05, CU09, RN-05

No hay pantalla `/clientes`. Admin gestiona cuentas Cliente en `/usuarios` (visitas e Historial si hay `clienteId`). `/clientes` redirige: Admin a `/usuarios?seccion=clientes` (filtro Rol = Cliente, luego se limpia el query al cambiar el filtro o limpiar); Empleado u otro rol a `/dashboard`. El Empleado no gestiona clientes en UI. Pedidos y Reservas siguen usando `GET /api/clientes`. El alta local de usuario Cliente no auto-crea ficha `Clientes`. Walk-ins (`UsuarioId` null) no aparecen en Usuarios.

### Datos de entrada

- [ ] CLI-01 Alta de cuenta Cliente en `/usuarios`: `Nombre` TXT-R, `Email` EMAIL-R, `Password` SECRETO, `RolId` Cliente. El alta local no crea fila `Clientes`. API `/api/clientes` (staff, para pedidos/reservas): `Nombre` TXT-R 100, `Telefono` TXT-R 30, `Email` EMAIL-O 150 y único si está informado, `UsuarioId` FK opcional, `Activo` BOOL.
- [ ] CLI-02 Probar teléfono con signos, prefijos y cero inicial en API `/api/clientes`; verificar conservación literal. Registrar si acepta caracteres sin una regla de formato documentada.
- [ ] CLI-03 Probar vinculación a usuario Cliente, de otro rol, inexistente y a uno ya asociado; quitar y restablecer vínculo. En Usuarios, ficha inactiva pero aún vinculada sigue exponiendo `clienteId` y `visitas`.
- [ ] CLI-04 Filtros de `/api/clientes` por búsqueda y activo FILTRO; consultar ficha, historial propio e historial por ID existente e inexistente. En `/usuarios`, filtro Rol = Cliente (también vía `?seccion=clientes`). Filas sin `clienteId`: visitas «—» y sin botón Historial.

### Procesos

- [ ] CLI-05 Crear cuenta Cliente en Usuarios; consultar visitas e historial desde la tabla si hay ficha. Conservar pedidos e historial previos. API `/api/clientes` sigue permitiendo consulta staff para asociar pedidos/reservas.
- [ ] CLI-06 Completar y consultar consumos sin cliente y con cliente asociado; ordenar y comprobar fechas, importes y productos del historial. Admin abre Historial desde Acciones de Usuarios (`GET /api/clientes/{id}/historial`) solo si la fila tiene `clienteId`. En el diálogo Admin las columnas siguen incluyendo pedido, fecha, tipo, estado, subtotal, total, descuento, cobrado. En `/mi-historial` del Cliente no hay columnas # ni Subtotal; visitas acumuladas se destacan. Un pedido cobrado por completo muestra estado `Cobrado`.
- [ ] CLI-07 Registrar visitas al completar el cobro; comprobar cobro parcial, cobro total, cobro dividido, pedido cancelado y reintento del último pago. La tabla de Usuarios refleja `visitas` de la ficha vinculada.
- [ ] CLI-08 En la quinta y décima visita aplicar descuento de fidelización del 10 % al crear el pedido; comprobar visitas vecinas, subtotal, total y redondeo. La visita se contabiliza al cobro completo.
- [ ] CLI-09 Anular un pago después de haber contabilizado una visita y confirmar el comportamiento actual del MVP: la anulación no disminuye el contador.
- [ ] CLI-10 Cliente A intenta listar, leer por ID y ver historial de Cliente B; comprobar ausencia de datos ajenos en pantalla y API. Empleado: `/clientes` redirige a `/dashboard`; no hay tarjeta Clientes en el panel.

## 4. Empleados, fichajes y liquidaciones — CU06, RN-07

### Datos de entrada

- [ ] EMP-01 No hay alta de ficha suelta (`POST /api/empleados` no disponible). La UI de gestión está en `/usuarios` (panel Ficha). `/empleados` redirige a `/usuarios` si Admin; si no, dashboard. Ficha ligada: la UI no muestra nombre propio; PUT puede traer nombre, el servidor persiste el de la cuenta (200). Ficha sin cuenta: `Nombre` TXT-R 100 editable. `PuestoId` FK de catálogo (null solo si la ficha legado no tenía puesto; si se informa debe existir; texto libre rechazado), `Telefono` TXT-O 30, `TarifaHora` DINERO mayor que cero, `UsuarioId` FK opcional y `Activo` BOOL. Al guardar la Ficha reenviar el `usuarioId` actual. Si la ficha ya está ligada, PUT con null → 400 (no desvincula). No mostrar UsuarioId en pantalla. Catálogo `GET /api/puestos` solo Admin, `[{id,nombre}]` ordenado por nombre.
- [ ] EMP-02 Asociar usuario existente activo de cualquier rol sin otra ficha; probar inactivo, inexistente y previamente asociado. Reenviar el mismo `usuarioId` ya grabado se permite aunque esté Inactivo o no sea Empleado. PUT con null sobre ficha ya ligada → 400.
- [ ] EMP-03 `PeriodoDesde` y `PeriodoHasta` FECHA: presentes, omitidos, iguales, invertidos, sin fichajes y con fichajes abiertos. Verificar el período calculado y almacenado. En la Ficha de personal no hay botón Preview. Al abrir, el período por defecto es día 1 del mes → hoy y horas, tarifa y monto se completan solos. Cambiar Desde o Hasta recalcula. Desde o Hasta vacío: «—», aviso de completar ambas fechas, Generar no envía. Hasta < Desde: «PeriodoHasta debe ser mayor o igual a PeriodoDesde.», Generar no envía. Rango válido con 0 horas: 0 h, tarifa guardada y monto 0. `/mis-horas` conserva Calcular.
- [ ] EMP-04 Filtros de fichas sin cuenta en `/usuarios` (búsqueda y solo activos; `GET /api/empleados` filtrado `usuarioId == null`); consultas por ID propio, ajeno e inexistente. Query `/usuarios?fichas=sin-cuenta` enfoca esa sección.

### Procesos

- [ ] EMP-05 Edición y baja/reactivación de la ficha desde el panel Ficha en `/usuarios` (checkbox Activo); el alta ocurre solo al crear o promover a Empleado. Consultar horas y liquidaciones anteriores después de la baja.
- [ ] EMP-06 Registrar entrada, segundo intento de entrada, salida, segundo intento de salida y salida sin entrada. Comprobar que solo existe un fichaje abierto por empleado.
- [ ] EMP-07 Registrar horas del empleado propio y tratar de registrar las ajenas como Empleado; probar rutas `me` y rutas con ID como Admin.
- [ ] EMP-08 Comprobar entrada UTC, salida UTC, horas de fichaje, redondeo a cuatro decimales y horas acumuladas; comprobar datos tras reiniciar la aplicación. En Ficha y en `/mis-horas`, fechas de reloj en hora local 24 h (DateTime API sin offset tratado como UTC). Un turno de 7 h no debe verse como 12:00 / 07:00. Carga manual: “Carga manual” + fecha + horas.
- [ ] EMP-09 Comparar vista previa de liquidación, importe guardado y nómina. Verificar tarifa aplicada y efecto de cambiar la tarifa después de liquidar. Preview y Generar usan la tarifa guardada. Cambiar InputNumber sin Guardar ficha no altera tarifa ni monto del preview. Tras Guardar ficha, horas, tarifa y monto se actualizan solos. Tras fichaje o carga manual también se refresca el preview.
- [ ] EMP-10 Repetir generación del mismo período y probar períodos contiguos y superpuestos; registrar si el producto define o impide duplicados, sin asumir una regla ausente.
- [ ] EMP-11 Probar permisos de Admin, Empleado, Cliente y anónimo en cada operación de empleado, fichaje y liquidación.
- [ ] EMP-12 Carga manual Admin (`POST /api/empleados/{id}/fichajes/manual`): fecha UTC (hoy inclusive, no futura) y horas > 0 hasta 24, máximo 4 decimales. Tipo Manual; suma `HorasTrabajadas` y entra al preview del día. Varias cargas el mismo día si no pasan 24. Fichaje abierto → 409. Empleado inactivo permitido. Empleado/Cliente 403; anónimo 401. El empleado no crea la carga.

## 5. Productos y menú — CU02, RN-03

### Datos de entrada

- [ ] PRO-01 Alta y edición: `Nombre` TXT-R 100, `Descripcion` TXT-O 500, `Precio` DINERO mayor que cero, `Categoria` TXT-R 50, `Imagen` TXT-O 500, `Etiquetas` TXT-O 300, `Activo` BOOL.
- [ ] PRO-02 Comprobar precisión de precio antes de guardar, al consultar y en un pedido. Examinar importes que redondearían a cero o excederían el tipo de la base.
- [ ] PRO-03 Comprobar conservación de descripción y etiquetas, y que la imagen representable se visualiza correctamente. Registrar direcciones de imagen inválidas sin asumir una regla de URL no documentada.
- [ ] PRO-04 FILTRO de búsqueda, categoría, etiqueta y solo activos; combinar filtros y verificar resultados sin coincidencias. En `/menu` no hay botón Filtrar. Buscar consulta al cambiar (debounce 300 ms). Categoría y Etiqueta son Select con Todas y solo valores presentes en los productos cargados; consultan al toque. Solo activos (solo Admin) recarga al toque y actualiza esas opciones. Empleado y Cliente envían siempre `soloActivos=true`. Limpiar filtro vacía Buscar y pone Categoría y Etiqueta en Todas; Admin: Solo activos vuelve a marcado; un solo load.

### Procesos

- [ ] PRO-05 Crear, editar, buscar y dar de baja lógica; verificar que un producto inactivo no se puede agregar a pedidos nuevos.
- [ ] PRO-06 Cambiar el precio o estado de un producto usado antes; los detalles de pedidos previos conservan precio unitario e importes históricos.
- [ ] PRO-07 Intentar crear, editar o eliminar como Empleado, Cliente y anónimo; comprobar que solo Admin modifica menú.
- [ ] PRO-08 Abrir un producto inexistente o dado de baja por URL directa y API; comprobar el comportamiento de las consultas por rol.

## 6. Pedidos y detalles — CU03, RN-04, RN-05, RN-19

### Datos de entrada

- [ ] PED-01 Alta y edición: `Tipo` ENUM `Local`/`ParaLlevar`, `ClienteId` FK opcional activo, `MesaId` FK opcional en el body, `Detalles` LISTA no vacía. Local sin `mesaId` o `mesaId` ≤ 0 → 400. `mesaId` inexistente → 400. ParaLlevar persiste `MesaId` null aunque el body traiga mesa. En UI el campo Mesa (Select de `GET /api/mesas`) aparece solo si tipo Local; no es número libre.
- [ ] PED-02 Cada detalle: `ProductoId` FK de producto activo y `Cantidad` ENTERO+; repetir fila, mezclar filas válidas e inválidas y consultar resultado tras rechazo.
- [ ] PED-03 Cambio de estado: ENUM `Listo`, `Entregado`, `Cancelado`; probar campo ausente, repetido, desconocido y transición inválida. `Cobrado` en el body → rechazo (el validador no lo acepta). PATCH desde `Cobrado` → 409.
- [ ] PED-04 Filtros por estado, tipo, rango de fecha/hora, cliente y producto FILTRO, FECHA y fecha/hora de consulta; probar límites del rango y propiedad de listados de Cliente. Staff: `clienteId` omitido = todos; `<= 0` o inexistente → 400; existente sin pedidos → 200 vacío; no exigir cliente activo. Rol Cliente ignora `clienteId`. `productoId` omitido = sin recorte; `<= 0` → 400 «productoId debe ser mayor a cero.»; inexistente → 400 «Producto {id} no encontrado.»; inactivo existente → 200; sin coincidencias → 200 vacío. El pedido entra si alguna línea tiene ese `productoId`; no se ocultan las demás líneas. Rol Cliente: `productoId` aplica acotado a sus pedidos. `orden` omitido o `recientes` = `FechaCreacion` DESC, `Id` DESC; `antiguos` = ASC; otro valor → 400 «orden debe ser recientes o antiguos.» En UI el filtro es en tiempo real, sin botón Filtrar; Desde y Hasta (`type=date`) y horas opcionales (`type=time`) arrancan vacíos. El instante civil se mapea en America/Argentina/Buenos_Aires vía Intl (no offset fijo ni UTC de Reportes): Desde 2026-12-20 sin hora → `desde=2026-12-20T03:00:00.000Z`; Desde 2026-12-20 14:30 → `desde=2026-12-20T17:30:00.000Z`; Hasta 2026-12-20 sin hora inclusivo → `hasta=2026-12-21T02:59:59.999Z`; Hasta 2026-12-20 14:30 → `hasta=2026-12-20T17:30:59.999Z`. Ambos vacíos no envían `desde`/`hasta`; solo una fecha está permitido. Hora sin fecha: no hay GET, aviso «Indicá la fecha si completás la hora.», tabla vacía; al vaciar la fecha se vacía su hora. Hasta menor que Desde (instantes BA): no hay GET, aviso «Hasta debe ser mayor o igual a Desde.», tabla vacía, sin intercambiar. El mismo minuto en ambos extremos es válido. Select Producto (Todos, filter) lista `GET /api/productos?soloActivos=false`; inactivos «Nombre (inactivo)»; el alta sigue `soloActivos=true`. Si falla el catálogo: Select solo Todos, aviso, listado usable. Botón de orden junto a Limpiar: default recientes; etiqueta «Más antiguos primero» o «Más recientes primero». Limpiar filtros (Admin y Empleado) restablece estado/tipo/cliente/acción/producto a Todos, vacía Desde/Hasta y horas, orden vuelve a recientes, quita el aviso y dispara un solo load. El Cliente no ve la barra de filtros. El filtro Estado incluye Cobrado (etiqueta «Cobrado»); staff ve selector Cliente (Todos + activos) y selector Acción (Todos / Entregar / Cobrar / Cancelar); Admin y Empleado ven Producto, horas y el botón de orden. Acción se aplica en el front sobre el listado ya filtrado/ordenado y se combina con Estado, Tipo, Cliente, Producto y fechas; `GET /api/pedidos` no recibe query `accion`. Entregar = Listo; Cancelar = EnPreparacion o Listo; Cobrar del filtro = Listo o Entregado con saldo pendiente mayor a 0.01. El botón Cobrar de la fila se oculta si el pedido no es cobrable (Cobrado o saldo ≤ 0.01). En fila Cobrado, solo Admin ve Pagos. `PedidoDto` expone `montoCobrado` y `saldo` y no expone `estadoAntesDeCobrado`. No hay columna Cliente ni columnas cobrado/saldo en la tabla.
- [ ] PED-05 `Estado`, `Subtotal`, `Total`, `DescuentoMonto`, `PrecioUnitario`, autor y fecha de creación DERIVADO; intentar enviar importes o autor arbitrarios y verificar resultado guardado.

### Procesos

- [ ] PED-06 Crear pedido sin cliente y con cliente activo; Local con mesa del catálogo; confirmar estado inicial `EnPreparacion`, detalle completo y cálculo de cada línea y total.
- [ ] PED-07 Editar tipo, cliente, mesa y lista de detalles mientras `EnPreparacion`; repetir cada edición en `Listo`, `Entregado`, `Cobrado` y `Cancelado` para comprobar RN-04. PUT sobre `Cobrado` → 409. Local exige mesa; ParaLlevar limpia mesa; Local→ParaLlevar limpia; ParaLlevar→Local exige mesa (RN-19).
- [ ] PED-08 Staff: `EnPreparacion` a `Listo` o `Cancelado`; `Listo` a `Entregado` o `Cancelado`. Intentar saltos, retrocesos, mismo estado y cambios desde estados finales. `Cobrado` es terminal para cocina: no se edita, no se cancela. Un `Listo` saldado ya es `Cobrado` y no se marca `Entregado`.
- [ ] PED-09 Cliente: listar, consultar y cancelar pedido propio en `EnPreparacion`; `PUT` → 403; en UI no hay Editar, ni columna #, ni barra de filtros. Intentar transiciones de cocina y acceso a pedidos de otro usuario.
- [ ] PED-10 Comprobar que precio del producto se toma del catálogo al crear o editar, y que una edición inválida no sustituye detalles ni cambia totales.
- [ ] PED-11 Aplicar descuento cuando el cliente tiene cuatro visitas completadas antes del pedido. Probar quinta visita, pedidos parciales y reintentos sin doble descuento.
- [ ] PED-12 Ejecutar cambios simultáneos de estado y edición del mismo pedido; comparar pantalla, API y filas persistidas.
- [ ] PED-13 Columna **Pedido** en `/pedidos`: Local con mesa muestra `Mesa {mesaNumero}` y debajo las líneas; Local legado con `MesaId` null muestra `Sin mesa`; ParaLlevar solo líneas. `PedidoDto` expone `mesaId` y `mesaNumero` (null si no hay). El Cliente ve la mesa. Dos Local pueden compartir la misma mesa. No se ocupa ni bloquea la mesa. En `/pedidos` del Cliente no hay columna #.

## 7. Pagos, caja y reportes — CU04, CU07, CU11, RN-08

### Datos de entrada

- [ ] PAG-01 Registro: `PedidoId` FK de pedido `Listo` o `Entregado`, `Metodo` ENUM `Efectivo`/`Tarjeta`/`Transferencia`, `Monto` DINERO mayor que cero. Cobro completo persiste `Cobrado`. Cobrar un pedido `Cobrado` → 409.
- [ ] PAG-02 Probar pedido `EnPreparacion`, `Cancelado`, `Cobrado`, inexistente, parcialmente saldado y totalmente saldado; importe inferior, igual y superior al pendiente. Cobro parcial no cambia el estado.
- [ ] PAG-03 Probar montos con más de dos decimales, redondeo a cero, límite monetario y diferencia en el límite de la tolerancia de cobro documentada en el servicio. Comparar el cobro realmente persistido.
- [ ] PAG-04 Caja por fecha FECHA; reportes `Desde`/`Hasta` FECHA, rango igual, invertido, de 366 y de 367 días inclusivos, ausente y sin movimientos.
- [ ] PAG-05 Identificadores de pago y de pedido FK en consultas y anulación; probar inexistentes y anular un pago ya anulado.

### Procesos

- [ ] PAG-06 Cobro completo por cada método; cotejar saldo del pedido, estado `Cobrado` y la columna correspondiente de caja. `Listo` cobrado completo queda `Cobrado`; `Entregado` cobrado completo queda `Cobrado`.
- [ ] PAG-07 Cobro dividido en dos o más pagos con diferentes métodos; sumar completados y comparar con total y caja. Probar exceso y reintento del último pago. El último pago que completa el saldo pasa el pedido a `Cobrado`.
- [ ] PAG-08 Anular como Admin un pago completado; comprobar cambio de estado del pago y reversión del método correcto en caja. Si el pedido estaba `Cobrado` y el saldo vuelve a > 0.01, restaura `Listo` o `Entregado` y deja `EstadoAntesDeCobrado` en NULL. Si el saldo sigue ≤ 0.01, permanece `Cobrado`. Repetir anulación y probar intento de Empleado. En UI, Admin abre Pagos en fila `Cobrado` sin registrar pago nuevo.
- [ ] PAG-09 Comprobar que la anulación no resta visitas según el comportamiento actual del MVP; examinar saldo restante y cualquier nuevo cobro posterior. Si nunca llegó a `Cobrado`, el estado del pedido no cambia.
- [ ] PAG-10 Cobros simultáneos, doble clic y pérdida de respuesta tras guardar; verificar que no hay sobrecobro ni caja divergente. Registrar defecto si una operación permitida deja estado inconsistente.
- [ ] PAG-11 Forzar error durante registro o anulación en ambiente de prueba; pago, caja y visita deben quedar enteros o revertirse juntos.
- [ ] PAG-12 Comprobar creación de una única caja por día UTC, totales por método, total derivado y cruces cercanos a medianoche. En `/caja`, debajo de los totales, listado de solo lectura: productos vendidos (nombre, cantidad, importe líneas; orden cantidad desc, nombre asc, productoId asc; sin ranking ni Select) y ventas cobradas (pedido, tipo, mesa si Local, total, fechaCobro, líneas y pagos Completado; orden fechaCobro asc, pedidoId asc). Universo = pedidos Cobrado cuya fecha de cobro (máx. FechaPago Completado) cae en la fecha UTC. Parcial no entra al listado; los totales sí lo incluyen (RN-08). Anulado no cuenta. Si anulación saca de Cobrado, sale del listado. Inactivo con venta cobrada aparece. Importe de líneas puede no coincidir con el total cobrado (RN-05). Día sin cobrados: totales visibles y «No hay productos cobrados en esta fecha.» Sin filtros de producto ni método. `GET /api/caja` y `/hoy` exponen `productos[]` y `ventas[]` (`[]` si vacío). PDF/CSV de caja y `GET /api/reportes/caja` siguen solo con totales.
- [ ] PAG-13 Consultar reportes de ventas, caja por rango y nómina; comparar cada total con pagos y liquidaciones persistidos. En Ventas, cotejar también el ranking `productos[]` (ranking, productoId, nombre, cantidadVendida, importeLineas) con pedidos Cobrado cuya fecha de cobro (máx. FechaPago Completado) cae en el rango UTC. Parcial no entra. Anulado no cuenta. Si el pedido deja de estar Cobrado, sale del ranking. Orden cantidadVendida desc, nombre asc. Incluir productos inactivos con ventas cobradas. El importe de líneas puede no coincidir con el total cobrado (RN-05 no se prorratea). No usar FechaCreacion ni Caja.Fecha para el ranking.
- [ ] PAG-14 Exportar cada reporte en PDF y CSV y caja diaria en PDF y CSV; abrir, comparar contenido, rango, importe, estado, caracteres y columnas con vista y base. En Ventas, PDF y CSV incluyen el ranking completo del rango aunque haya filtro de producto; si Producto no es Todos, la vista avisa: «PDF y CSV exportan el rango completo, no el filtro de producto.» En Nómina, PDF y CSV exportan el rango completo aunque haya filtro de empleado; si hay texto de búsqueda, la vista avisa: «PDF y CSV exportan el rango completo, no el filtro de empleado.» PDF y CSV quedan deshabilitados si no hay reporte cargado o el rango es inválido.
- [ ] PAG-15 Probar permisos de consulta de caja para Admin/Empleado y de reportes para Admin; probar Cliente y anónimo.
- [ ] PAG-16 En Reportes → Nómina, buscar empleado por nombre (trim, coincidencia parcial, case-insensitive sobre `empleadoNombre`). Vacío o solo espacios muestran todas las líneas del rango. Totales Horas y Monto sobre las filas visibles. Sin coincidencias: «No hay liquidaciones para ese empleado.» y totales 0. Rango sin liquidaciones: «Sin liquidaciones que intersecten el rango.» El campo no aparece en Ventas ni Caja. El texto puede persistir al cambiar de pestaña y se reaplica al volver a Nómina. El filtro se aplica al tipear. Actualizar recarga el rango y reaplica el filtro. Limpiar filtros vacía también Buscar empleado.
- [ ] PAG-17 En Reportes (Ventas, Caja y Nómina), Limpiar filtros vacía Desde, Hasta, Día y Buscar empleado, pone Producto en Todos, pone el reporte en null (sin tablas ni totales), no llama a la API y muestra «Elegí un rango de fechas para consultar el reporte.» Las fechas no vuelven al default del mes. El default (1.º UTC → hoy UTC) solo aplica al entrar a `/reportes`.
- [ ] PAG-18 En Reportes, el campo «Día (UTC)» al elegirse pone Desde = Hasta = Día y consulta. Si Desde y Hasta quedan iguales, Día se sincroniza. Si Desde ≠ Hasta, Día se vacía. Día vacío no borra el rango. Cambiar Día/Desde/Hasta consulta solo; no hay botón Consultar; Actualizar se mantiene. Falta Desde o Hasta: no hay GET, datos vacíos, mensaje de elegir rango. Hasta < Desde: no hay GET, aviso «Hasta debe ser mayor o igual a Desde.», datos vacíos. Respuestas viejas se ignoran por contador de secuencia.
- [ ] PAG-19 En Reportes → Ventas, el Select «Producto» arranca en Todos, tiene filtro y lista el catálogo (`soloActivos: false`; inactivos como `Nombre (inactivo)`). Si el ranking trae un productoId ausente del catálogo, esa opción aparece con el nombre del ranking. Filtra el ranking por productoId. Totales del bloque ranking sobre filas visibles. La columna `#` conserva el ranking original. No altera totales por método ni la tabla diaria. Cambiar el Select no dispara GET de ventas. Cambiar fechas reaplica el producto. Producto sin ventas en el rango: «Este producto no tiene ventas cobradas en el rango.» y totales 0. Todos y ranking vacío: «Sin productos cobrados en el rango.» Actualizar recarga rango y catálogo y mantiene el producto. Si falla el catálogo: Select solo Todos, aviso, ranking sin filtro usable. El Select no aparece en Caja ni Nómina. Nómina sigue con Buscar empleado por texto.

## 8. Reservas, cupo de ambiente y mesas — CU08, RN-06

### Datos de entrada

- [ ] RES-01 Reserva: `AmbienteId` en el alta, `Fecha` FECHA requerida, `HoraInicio` y `HoraFin` HORA, `Personas` 1..100 y `ClienteId` FK según rol. El cupo se calcula por capacidad del ambiente.
- [ ] RES-02 Probar personas por debajo, en y por encima de la capacidad libre del ambiente; ambiente sin mesas; 26 personas en un ambiente cuyas mesas suman menos de 26 si el cupo alcanza; personas > 100 → 400.
- [ ] RES-03 Probar para staff cliente activo, inactivo, inexistente y omitido; para Cliente, propio, ajeno y omitido con cuenta vinculada y sin vincular.
- [ ] RES-04 Cambiar estado ENUM `Cancelada`/`Finalizada`, tanto en reserva confirmada como en reserva finalizada o cancelada.
- [ ] RES-05 Filtro de staff por fecha obligatoria y ambiente opcional; valor de ambiente inválido; listado de Cliente con reservas propias y ajenas. En `/reservas` staff no hay botón Filtrar; se conserva Ver agenda (recarga la fecha visible con los demás filtros; no resetea). Default al entrar: hoy. Sin fecha: no hay GET, «Elegí la fecha de la agenda.», tabla vacía. Al cambiar Fecha, Ambiente, Cliente, Hora desde o Hora hasta se aplica en tiempo real. Cliente Select con filtro: Todos + `GET /api/clientes?activo=true`, etiqueta Nombre · teléfono. `ambienteId` omitido = todos; `<= 0` o inexistente → 400. `clienteId` omitido = todos; `<= 0` o inexistente → 400; existente sin reservas → 200 vacío; no exigir activo. Horas `type=time` opcionales, vacías al inicio, TIME civil BA (no UTC). Inclusión por solape; contacto de extremos no entra. Ambas vacías: día completo. Solo desde D: HoraFin > D. Solo hasta H: HoraInicio < H. Ambas: HoraInicio < H y D < HoraFin. Hora hasta ≤ Hora desde: UI sin GET y aviso «Hora hasta debe ser posterior a Hora desde.»; API 400. Formato de hora inválido → 400. Una sola hora es válida. Limpiar filtros: Fecha=hoy, Ambiente=Todos, Cliente=Todos, horas vacías, quita avisos y recarga una vez. Tras alta/edición staff, la agenda toma la fecha del formulario. Si falla el catálogo de clientes: Select en Todos, aviso, agenda usable. Rol Cliente: sin barra staff; ignora `ambienteId`, `clienteId` y horas.

### Procesos

- [ ] RES-06 Crear reserva y consultar ambiente, cliente, personas, horario, estado `Confirmada`, autor y fecha.
- [ ] RES-07 Mismo día y ambiente: intervalo idéntico, dentro de otro, que contiene a otro, que cruza inicio, que cruza fin, que toca el comienzo o fin sin cruzar. 60+41 superpuestas → 409; 60+40 → ok. Pico: 40 pers. 12:00-13:00 y 40 pers. 13:00-14:00; solicitud 12:00-14:00 de 60 cabe y de 61 no. Repetir en otra fecha y en otro ambiente.
- [ ] RES-08 Repetir la reserva tras cancelar o finalizar la anterior y comprobar disponibilidad según el estado `Confirmada`.
- [ ] RES-09 Crear simultáneamente dos reservas incompatibles; comprobar si se evita el solapamiento en la base. Registrar defecto reproducible si ambas se confirman.
- [ ] RES-10 Cliente consulta y cancela solo la reserva propia; staff finaliza o cancela una confirmada; repetir acciones y comprobar rechazo sobre estado terminal.
- [ ] RES-11 Probar acceso a reserva ajena por ID y la consistencia del listado y la pantalla después de cambiar el estado.
- [ ] RES-12 Alta y edición: Personas y Ambiente. No hay selector de mesas. El diálogo muestra el cupo disponible.
- [ ] RES-13 Editar una Confirmada (`PUT /api/reservas/{id}`): staff cualquier Confirmada; Cliente solo la propia. Cliente no cambia `clienteId` a otro (403). Cancelada o Finalizada: 409. Botón Editar solo en Confirmada. Recargar agenda tras guardar. Staff: la fecha de la agenda pasa a la fecha del formulario y se recarga con los demás filtros vigentes.
- [ ] RES-14 Edición con solape de otra Confirmada: 409. Mismo horario propio: 200 (auto-exclusión). Contacto de extremos: permitido.
- [ ] RES-15 Al llegar horaFin en America/Argentina/Buenos_Aires, Confirmada pasa a Finalizada sola. GET de listado o detalle puede persistir ese cambio. Cancelada vencida queda Cancelada. Antes de horaFin sigue Confirmada.
- [ ] RES-16 Alta o edición con horaFin ya cumplido: 400. Staff puede finalizar a mano una Confirmada vigente.
- [ ] RES-17 No mutar las reservas de semilla del script: 2027-01-08 20:00-22:00 (2 pers., Ambiente 1), 2027-01-09 21:00-23:00 (5 pers., Ambiente 1), 2027-01-10 13:00-15:00 (8 pers., Ambiente 1), 2027-01-11 20:00-22:00 (4 pers., Ambiente 2) y 2026-12-15 20:00-22:00 Finalizada. Si una prueba necesita datos, crear reservas nuevas y cancelar la de prueba si se puede.

## 9. Inventario y movimientos — CU12, RN-09, RN-10, RN-18

### Datos de entrada

- [ ] INV-01 Ítem: `Nombre` TXT-R 100 y único, `Descripcion` TXT-O 300, `Unidad` ENUM `Unidad`/`Kg`/`g`/`L`/`ml`/`Botella`/`Lata`/`Caja`/`Docena`/`Barril`, `StockMinimo` STOCK obligatorio, mayor a cero y no mayor que la cantidad inicial, `CantidadInicial` STOCK obligatorio y mayor a cero, `Activo` BOOL, `ProveedorId` FK obligatorio en el alta (habitual; Otro vale para minorista o compra ocasional), `PrecioCompra` decimal 10,2 obligatorio y mayor a cero (unitario en la unidad del ítem).
- [ ] INV-02 Editar nombre, descripción, mínimo, activo y proveedor habitual; intentar alterar unidad, cantidad actual y precio de compra mediante campos adicionales. Si la cantidad actual es mayor a cero, un mínimo mayor que esa cantidad se rechaza; con cantidad actual cero el mínimo solo debe ser mayor a cero. Comprobar que la cantidad actual solo cambia por movimientos y que PUT no pisa `PrecioCompra`. PUT trata `proveedorId` como valor nuevo (null limpia). El front reenvía el habitual al desactivar. En UI el precio de compra se muestra en solo lectura.
- [ ] INV-03 Movimiento: `Tipo` ENUM `Entrada`/`Salida`, `Cantidad` STOCK positiva, `Motivo` TXT-O 200, `ProveedorId` FK opcional solo para entrada, `PrecioCompra` obligatorio y mayor a cero en Entrada, omitido o null en Salida, ID de ítem FK en ruta.
- [ ] INV-04 Filtros en tiempo real de búsqueda, activo, unidad y proveedor FILTRO; la consulta no ofrece Solo en alerta; q matchea nombre, descripción, proveedor habitual y proveedores de entradas históricas (p. ej. Almacen Central aunque el habitual esté vacío). El selector de proveedor lista esos nombres y `proveedorId` filtra habitual o entrada histórica; id inexistente 400. `GET /api/inventario/proveedores` es Admin y Empleado, sin catálogo. unidad vacía = todas; unidad inválida 400; unidad=Kg solo Kg. La consulta muestra las columnas Cantidad actual y Precio de compra, y no muestra las columnas Unidad ni Alerta. Precio null se muestra «—». El historial de movimientos muestra Cantidad adquirida y Precio de compra, con ítem existente, inactivo e inexistente.

### Procesos

- [ ] INV-05 Alta sin cantidad inicial, con cantidad inicial cero, con stock mínimo mayor que la cantidad inicial, sin proveedor, sin precio de compra o con precio cero: rechazo. Alta con mínimo igual o menor que la cantidad inicial: válida. Alta válida: movimiento inicial con el mismo `ProveedorId` y el mismo `PrecioCompra`; el ítem queda con ese precio. Alta con Otro: graba ese habitual. Alta inactiva: rechazo, porque la cantidad inicial genera movimiento. Proveedor inactivo o inexistente en alta o al cambiar el habitual: rechazo. Reenviar el mismo habitual inactivo: permitido.
- [ ] INV-06 Registrar entrada, salida menor que la cantidad actual, salida igual a la cantidad actual y salida superior; comprobar cantidad antes y después, fecha, autor y motivo. Entrada sin precio o con precio cero: rechazo. Entrada posterior pisa `StockItems.PrecioCompra`. Salida con precio: 400 «Una salida no lleva precio de compra.» y el precio del ítem no cambia.
- [ ] INV-07 Registrar dos salidas simultáneas cuyo total excede el disponible; confirmar ausencia de cantidad actual negativa y de movimientos inconsistentes.
- [ ] INV-08 Intentar entrada o salida de ítem inactivo. Intentar editar o eliminar un movimiento registrado mediante API y comprobar conservación de historial.
- [ ] INV-09 Cambiar mínimo desde debajo a encima de la cantidad actual y viceversa; comprobar que la edición no cambia cantidad ni crea aviso.
- [ ] INV-10 Registrar salida que cruza desde cantidad actual superior al mínimo hasta el mínimo, continuar en alerta, reponer y volver a cruzar; comprobar avisos en cada cruce correcto.
- [ ] INV-11 Forzar error al guardar movimiento o notificaciones; cantidad actual, movimiento y avisos se guardan juntos o se revierten juntos.
- [ ] INV-12 Comprobar permisos de lectura de Admin/Empleado, modificación exclusiva de Admin y rechazo de Cliente/anónimo. GET list/alertas/{id} devuelven `proveedorId`, `proveedorNombre` y `proveedorActivo` (habitual), `ultimoProveedorEntradaId`, `ultimoProveedorEntradaNombre`, `ultimoProveedorEntradaActivo` y `precioCompra`. GET movimientos devuelve `precioCompra`. Empleado ve el nombre y el precio en Inventario (habitual o última entrada) y no llama `GET /api/proveedores`. Ítems y movimientos previos pueden mostrar precio «—».
- [ ] INV-13 Entrada posterior: selector default = habitual si está activo; se puede cambiar o vaciar. Body con `proveedorId` null no copia el habitual. Registrar entrada no actualiza el habitual. Cambiar el habitual no reescribe movimientos. El campo precio de compra es obligatorio en Entrada y no se muestra en Salida. El hint indica precio por 1 unidad, no el total de la compra.

## 10. Proveedores y notificaciones — CU12, CU18, CU13, RN-11, RN-12

### Datos de entrada

- [ ] PRV-01 Proveedor: `Nombre` TXT-R 100 y único, `Contacto` TXT-O 100, `Telefono` TXT-O 30, `Email` EMAIL-O 150 sin unicidad exigida y `Notas` TXT-O 300. El alta en UI es Nuevo usuario → categoría Proveedor; no hay diálogo ni botón Nuevo proveedor. El nombre admite números y no exige 4 letras.
- [ ] PRV-02 `Activo` BOOL en alta y edición; FILTRO de búsqueda y estado; alta, edición y consulta de un proveedor inexistente o inactivo.
- [ ] NOT-01 ID de aviso FK: propio sin leer, propio leído, ajeno e inexistente. `Leida`, `LeidaUtc`, destinatario, tipo, ítem y movimiento son DERIVADO.

### Procesos

- [ ] PRV-03 Baja lógica y reactivación si la edición la admite; no anular FKs. La edición del catálogo se hace en la Ficha del proveedor (`PUT /api/proveedores/{id}`): nombre, contacto, teléfono, email, notas y Activo. Listado de inventario muestra el nombre; si el habitual está inactivo, marcar «(inactivo)». Mantener vínculos históricos de movimientos al modificar o dar de baja el proveedor.
- [ ] PRV-04 Entrada con proveedor activo, sin proveedor, con inactivo o inexistente; salida con proveedor informado o ausente. El vínculo se fija al insertar. Alta inicial con cantidad y proveedor graba ese `ProveedorId` en el movimiento.
- [ ] PRV-05 Intentar crear, editar, desactivar y consultar `GET /api/proveedores` (listado e id) como Empleado, Cliente o anónimo; solo Admin accede al catálogo. CRUD Admin en `/usuarios`, misma lista que las cuentas, filtro Rol = Proveedor. El alta es Nuevo usuario con categoría Proveedor. Toda fila Proveedor tiene Ficha y Activar/Desactivar; no hay lápiz. Edición, Ficha y Activar/Desactivar no cambian. `/proveedores` redirige: Admin a `/usuarios?seccion=proveedores`, Empleado a `/inventario`, otro rol a `/dashboard`.
- [ ] PRV-06 Ficha de proveedor (`GET /api/proveedores/{id}/ficha`): Admin 200; Empleado y Cliente 403; anónimo 401; id inexistente 404. Proveedor inactivo: 200. GET no escribe. Productos = unión de habitual (`StockItems.ProveedorId`) e histórico (al menos una Entrada con ese `ProveedorId`), sin duplicar. El contrato de ítems es `stockItemId` + `nombre`. En UI la Ficha lista solo nombres de productos asociados, sin cantidad actual, unidad, historial ni otros datos de Inventario. Un proveedor con entradas y habitual vacío debe listar los nombres de esas entradas.
- [ ] NOT-02 Crear aviso al pasar de cantidad actual fuera de alerta a `cantidad actual <= mínimo` en ítem activo; uno por cada Admin activo y ninguno duplicado por el mismo movimiento.
- [ ] NOT-03 Verificar ausencia de aviso por alta inicial, edición de mínimo, salida rechazada, movimiento que mantiene alerta y entrada que no cruza el umbral.
- [ ] NOT-04 Repetir el cruce sin administradores activos; movimiento y cantidad actual deben guardarse aunque no haya destinatarios.
- [ ] NOT-05 Bandeja y conteo propios; campana arriba a la derecha en cualquier pantalla de Admin o Empleado con el número de no leídas; clic abre `/notificaciones`; búsqueda en tiempo real sin botón Filtrar; marcar leído y repetir marcado; marcar no leído y ver el estado No leída y el conteo. Verificar usuario, hora, tipo y actualización del contador. Cliente no ve la campana.
- [ ] NOT-06 Intentar leer o marcar aviso ajeno como Admin o Empleado; probar acceso como Cliente y anónimo.

## 11. Promociones e historia — CU14 a CU17, RN-13, RN-14

### Datos de entrada

- [ ] PMO-01 Alta/edición: `Nombre` TXT-R 100, `Descripcion` TXT-R 500, `Tipo` ENUM `Comida`/`Bebida`/`Picada`/`Comida y bebida`, `ComprasCada` entero mayor o igual a 1, `VigenteDesde` y `VigenteHasta` FECHA y relación `hasta >= desde`, `Activo` BOOL en edición. Tipo inválido o compras menores a 1: 400.
- [ ] PMO-02 FILTRO por texto, activo y vigente. Probar vigencia en el día inicial y final UTC, anterior, posterior y durante el cambio de fecha UTC. El texto también puede coincidir con el tipo.
- [ ] HIS-01 Edición única: `Titulo` TXT-R 120 y `Texto` TXT-R 4000; saltos de línea, espacios exteriores y máximo después del recorte. `ActualizadoUtc` y autor son DERIVADO.

### Procesos

- [ ] PMO-03 Admin crea, modifica y desactiva; el catálogo de Admin no depende de sus compras. Cliente ve solo las suyas activas al múltiplo de pedidos Cobrado. Empleado y anónimo no acceden.
- [ ] PMO-04 Consultar promoción activa, inactiva, futura y vencida por listado e ID; comprobar visibilidad por rol. Con comprasCada 5: 4, 6 y 9 compras no la muestran; 5, 10 y 15 sí. Local y ParaLlevar suman. EnPreparacion, Listo, Entregado y Cancelado no suman. El pedido de otra ficha no suma. Sin ficha, lista vacía. Al verla se graba ClientePromociones; al salir del múltiplo la fila queda y la promoción deja de listarse.
- [ ] PMO-05 Con promoción vigente, crear y cobrar pedido con y sin fidelización; promoción no altera subtotal, total ni descuento automático ni visitas.
- [ ] PMO-06 Como Empleado, en alta y edición de un pedido EnPreparacion, el desplegable lista la general y las del cliente que ya cumplen el múltiplo. Sin cliente, solo la general. Con 4 cobrados y cada 5, esa no aparece. El Cliente no puede asignarla. El total no cambia.
- [ ] HIS-02 Leer historia con Admin, Empleado y Cliente autenticados; sin sesión debe rechazarse. Editar solo como Admin.
- [ ] HIS-03 Volver a leer tras edición, reinicio de la API y reinicialización de datos; verificar una sola fila, texto conservado, autor y fecha correctos.
- [ ] HIS-04 Intentar crear otra historia o modificar otros datos desde la solicitud; confirmar que sigue existiendo un único contenido institucional.
- [ ] HIS-05 Comprobar que actualizar la historia no altera productos, precios, promociones, pedidos ni el historial de consumo del cliente.

## 12. Procesos integrados, infraestructura y cierre

### Recorridos completos

- [ ] E2E-01 Login por rol, dashboard, menú y navegación directa; cerrar y reabrir sesión. El panel Cliente agrupa Salón, Carta y avisos, y Mi cuenta (incluye Mi perfil).
- [ ] E2E-02 Crear cuenta Cliente en `/usuarios` (o usar una existente con ficha) y producto, generar pedido, llevarlo a `Listo`, cobrarlo, verificar caja, reporte e historial (Admin en Usuarios si hay `clienteId`; Cliente en `/mi-historial`); repetir con pedido para llevar. No usar `/clientes` como pantalla de alta.
- [ ] E2E-03 Completar visitas previas, generar pedido de quinta visita con descuento, dividir pago, verificar contador, caja, historial y reporte.
- [ ] E2E-04 Crear reserva, consultar disponibilidad, rechazar conflicto, cancelar y crear otra reserva en el horario liberado.
- [ ] E2E-05 Crear usuario rol Empleado en `/usuarios`, abrir Ficha, fichar entrada y salida, comprobar que horas, tarifa y monto se completan solos al elegir el período, registrar liquidación, consultar nómina y exportar. No hay botón Preview en la Ficha. `/empleados` redirige a `/usuarios`.
- [ ] E2E-06 Crear proveedor en Usuarios desde Nuevo usuario → categoría Proveedor e ítem con habitual, registrar entrada y salida que active alerta, leer aviso, reponer y volver a cruzar el mínimo. `/proveedores` redirige según rol.
- [ ] E2E-07 Crear promoción de un tipo con comprasCada, comprobar que el cliente la ve solo en el múltiplo de pedidos Cobrado (salón o para llevar) y que no altera el importe; editar historia y comprobar lectura por perfiles.

### Regresión basada en el recorrido funcional del 26/09/2026

Fuente: `docs/evidencia-flujos/Patio-El-Olvidado-flujos.pdf`, páginas 1–18. Las capturas muestran una prueba histórica en la base de desarrollo, con API en `localhost:5186` y frontend en `localhost:5173`. Los identificadores de registros, saldos y fechas de esa prueba son referencias para comparar el recorrido. Antes de ejecutarla nuevamente, preparar datos equivalentes en una base de prueba aislada y registrar los nuevos identificadores. La promoción histórica terminó el 31/10/2026, por lo que para comprobar visibilidad vigente corresponde crear una con fechas vigentes en el momento de la nueva prueba.

- [ ] EV-01 Repetir ingreso como Admin y comprobar login, panel y navegación a todos los módulos visibles; comparar las pantallas actuales con las capturas de las páginas 2–3. Probar recuperación de contraseña y registrar si el correo llega en el ambiente evaluado.
- [ ] EV-02 Abrir menú con los productos existentes y dar de alta un postre con categoría y precio; verificar la fila nueva, su ficha y su persistencia como en la página 4. Comprobar que los productos anteriores permanecen intactos.
- [ ] EV-03 Preparar un cliente con cuatro visitas y crear un pedido local. Verificar inmediatamente subtotal, descuento automático del 10 %, total y estado en preparación; comparar el aviso y las vistas de las páginas 5–7.
- [ ] EV-04 Registrar por separado las visitas **antes de crear el pedido**, **tras crearlo**, **después de marcarlo listo** y **al completar el cobro**. El PDF histórico muestra el descuento al crear el pedido; el servicio actual incrementa `Cliente.Visitas` al completar el pago. Comprobar ambos momentos por separado y verificar que el descuento y el contador se corresponden con la regla vigente.
- [ ] EV-05 Marcar el pedido `Listo`, cobrarlo en efectivo y consultar saldo, pago, estado y caja diaria. Verificar que el total cobrado coincide con el descuento del pedido, que el pedido queda `Cobrado` en API y UI, y que caja muestra el mismo importe en efectivo, como en las páginas 6–8.
- [ ] EV-06 Consultar agenda vacía, crear una reserva de dos personas en Ambiente 1 en un horario disponible, volver a consultar y enviar una reserva que supere el cupo. Comparar la confirmación y el rechazo con la página 9.
- [ ] EV-07 Como Admin, comprobar `/usuarios` (listado sin lápiz; columnas Nombre, Email, Rol, Estado, Visitas y Acciones, sin Último acceso; un solo botón Nuevo usuario, también con filtro Proveedor; categoría Proveedor en el alta; Ficha en Admin, Empleado, Cliente y Proveedor; Historial solo si hay `clienteId`; Resumen solo dentro de la Ficha de Admin/Cliente; Fichas sin cuenta solo si hay filas y solo con Ficha; proveedores en la misma lista, filtro Rol = Proveedor; Ficha de personal sin botón Preview) y que `/empleados` y `/clientes` redirigen. Como Empleado, entrar al panel, consultar horas, fichar entrada y salida y verificar que no queda un fichaje abierto. Contrastar con las páginas 10–12.
- [ ] EV-08 Crear un ítem `Kg` con cantidad inicial mayor que el mínimo y proveedor (Otro vale), registrar una salida que cruce el mínimo, consultar cantidad actual y aviso no leído, marcarlo leído y volver a marcarlo no leído. Crear proveedor en Usuarios, asignarlo como habitual y verificar inventario. `/proveedores` ya no es pantalla propia. Comprobar en base el movimiento inicial, el de salida y el aviso asociado.
- [ ] EV-09 Crear una promoción activa con vigencia que incluya el día UTC de la prueba, tipo y comprasCada, y editar la historia. Comprobar listado de Admin y que el Cliente la ve solo si sus pedidos Cobrado llegan al múltiplo. Conservar el importe del pedido. Las páginas 15, 17 y 18 muestran el aviso global anterior; la regla vigente es RN-13.
- [ ] EV-10 Generar reporte de ventas para un rango que incluya el cobro y comprobar el método, importe, fecha UTC y cantidad de pagos frente a caja y pago, como en la página 16. Comprobar también el ranking de productos del pedido cobrado (cantidad e importe de líneas) y que un cobro parcial no aparece en ese ranking.
- [ ] EV-11 Ingresar como Cliente y comprobar panel, menú, historia, promociones vigentes, pedidos propios, reservas propias e historial propio. Intentar acceder a datos y módulos administrativos fuera de su rol; comparar con las páginas 17–18.

### Interfaz, API, base y rendimiento

- [ ] TEC-01 Ejecutar `dotnet build` y `dotnet test` de la solución; registrar salida, versión y pruebas omitidas o fallidas.
- [ ] TEC-02 Ejecutar `npm ci` y `npm run build`; comprobar chequeo de tipos, arranque del frontend y configuración de URL de la API.
- [ ] TEC-03 Contrastar formularios, servicios Vue, contratos Swagger, DTO y SQL; repetir entradas válidas e inválidas por interfaz y API.
- [ ] TEC-04 Probar carga, lista vacía, error de validación, error de servidor, desconexión, sesión expirada y doble envío en cada formulario que escribe datos.
- [ ] TEC-05 Inicializar base vacía desde script, verificar claves y restricciones, ejecutar API, reiniciar con datos existentes y restaurar un respaldo en base de prueba.
- [ ] TEC-06 Comprobar índices y unicidad documentados, relaciones y precisión decimal; contrastar esquema SQL con `AppDbContext` y entidades.
- [ ] TEC-07 Probar rutas por URL directa, teclado, resoluciones pequeñas y navegadores Chrome, Firefox y Edge, además de visualización en Android e iOS.
- [ ] TEC-08 Medir los objetivos documentados de respuesta inferior a dos segundos con 100 usuarios concurrentes, más de 500 productos y 50 empleados; registrar ambiente y método de medición.
- [ ] TEC-09 Medir disponibilidad del 99 % durante el período definido y comprobar usabilidad de los flujos básicos con una persona nueva en menos de 30 minutos.
- [ ] TEC-10 Repetir recorridos E2E en PRE sobre la versión candidata, comprobar correo de recuperación, configuración de base y exportaciones.

### Criterio de veredicto

Registrar defectos con severidad, pasos reproducibles, ambiente, commit, evidencia y responsable. Un resultado `Aprobado` requiere todos los recorridos críticos aprobados y los casos obligatorios pertinentes con evidencia. Un fallo en acceso a datos ajenos, cobro/caja, stock, reservas superpuestas, fichajes de terceros o pérdida de datos bloquea la aprobación. Tras una corrección repetir el caso fallido y el recorrido integrado relacionado.
