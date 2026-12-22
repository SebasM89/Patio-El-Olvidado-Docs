Flujo General
Autenticación
→ (rama local) email + password → JWT
→ (rama Google) GIS id_token → validar → link o alta Cliente → JWT
→ Dashboard según rol (Cliente: grupos Salón, Carta y avisos, Mi cuenta; ícono de carrito al lado de Cerrar sesión)

Flujo promoción de roles (RN-16)
Google primer login → siempre Cliente (+ ficha Clientes)
→ Admin abre Ficha y cambia RolId (Admin|Empleado)
→ misma TX: desvincular Clientes (UsuarioId null, Activo 0)
→ si el destino es Empleado y la cuenta no tiene ficha: crear ficha vinculada o vincular ficha existente sin usuario (puesto, tarifa, teléfono); el nombre de la ficha queda igual al de la cuenta
→ si la cuenta ya tiene ficha de empleado: se reutiliza; el cambio de rol no pone Empleados.UsuarioId en null
→ revocar refresh tokens
→ no auto-Cliente al democionar
→ último Admin activo no puede perder el rol
→ alta incompleta de Empleado no deja usuario huérfano

Flujo Pedidos
Menú (Cliente: columna Pedir, carrito en sessionStorage `patio.carrito.v1.{usuarioId}`)
→ Pedido (Local: cantidad de personas 1..100, default UI 2; ParaLlevar: sin personas; personal: promoción general o la disponible del cliente, sin cambiar el total). Cliente: Nuevo pedido en `/pedidos` redirige a `/menu`; Confirmar crea EnPreparacion; Pagar crea el pedido, abre `Pagar pedido #N` y cobra el saldo completo solo al confirmar Pagar saldo completo. Cerrar no cobra.
→ Listado: columna Pedido (Local con personas → `N persona` / `N personas` + líneas; Local legado → `Sin personas` + líneas; ParaLlevar → solo líneas). Filtro en tiempo real por estado (incluye Cobrado), tipo, Producto, Desde/Hasta con hora opcional (instante civil San Francisco, Córdoba → UTC ISO con Z; Hasta inclusivo al minuto o al día), cliente y acción (staff: Entregar / Cobrar con saldo pendiente / Cancelar); sin botón Filtrar. Botón de orden junto a Limpiar (default recientes). Limpiar filtros restablece Todos (incluye Producto), vacía fechas y horas y vuelve el orden a recientes. Hora sin fecha o Hasta menor que Desde: aviso y tabla vacía, sin GET. Cliente no ve filtros, ni columna #, ni Editar; en `/pedidos` ve solo En preparación; Ver historial abre `/pedidos/historial` con todos sus pedidos; cancela y crea de nuevo; puede pagar un pedido propio pendiente. Staff: el botón Cobrar se oculta si el pedido no es cobrable. Pedido pagado por el Cliente aparece Cobrado y sin botón Cobrar. En fila Cobrado, Admin ve Pagos.
→ Cancelación automática: EnPreparacion o Listo con 2 horas o más desde FechaCreacion UTC pasa a Cancelado (RN-21). Entregado, Cobrado y Cancelado no se tocan.
→ Cocina (Listo saldado ya es Cobrado: no se marca Entregado)
→ Pago: cobro completo → Cobrado (también desde EnPreparacion si cobra el Cliente); parcial staff no cambia el estado. Cliente paga saldo completo.
→ Caja del día (Admin y Empleado; enlace desde Pedidos): Fecha UTC, totales RN-08, listado de solo lectura de productos vendidos y ventas cobradas (pedidos Cobrado por fecha de cobro; parcial no entra). En `/caja` las ventas cobradas muestran hasta 5 ítems; Ver todo abre `/caja/ventas` de a 10. Sin filtros de producto ni método. Día sin cobrados: «No hay productos cobrados en esta fecha.»
→ Anulación Admin: si el saldo vuelve a > 0.01, restaura EnPreparacion, Listo o Entregado y el pedido sale del listado de caja

Flujo Empleados
Alta de usuario rol Empleado (Usuarios) → ficha vinculada
→ En /usuarios abrir Ficha de cualquier cuenta o de Fichas sin cuenta
→ Si hay cuenta: editar datos de cuenta (Guardar cuenta); si hay ficha ligada, Empleados.Nombre = Usuarios.Nombre
→ Si hay ficha de personal ligada: edición de puesto, tarifa, teléfono y activo; sin campo de nombre propio; Guardar ficha reenvía UsuarioId y no desvincula; el servidor persiste el nombre de la cuenta
→ Si la ficha no tiene cuenta: Nombre editable
→ Fichaje
→ Horas
→ Liquidación: al abrir o cambiar Desde/Hasta se completan horas, tarifa guardada y monto; Generar registra. Sin botón Preview.
→ /empleados redirige a /usuarios
→ /mis-horas solo rol Empleado (conserva Calcular)

Flujo Clientes
Admin en Usuarios → alta de cuenta Cliente (sin auto-crear ficha en alta local)
→ Tabla: visitas e Historial si hay ficha vinculada (`clienteId`)
→ Fidelización (RN-05) al crear pedido / cobro
→ `/clientes`: Admin redirige a `/usuarios?seccion=clientes`; Empleado lista y registra la ficha (`POST /api/clientes`); la búsqueda es en tiempo real, sin botón Buscar; Limpiar filtros vacía Buscar; la tabla muestra hasta 15 filas por página y paso a la siguiente; otro rol vuelve a `/dashboard`
→ Cliente: `/mi-perfil` y `/mi-historial` (sin # ni Subtotal; visitas acumuladas destacadas)
→ Pedidos y Reservas asocian cliente vía `GET /api/clientes`

Flujo Menú
Abrir `/menu`
→ Filtros en tiempo real: Buscar (debounce 300 ms); Categoría y Etiqueta en Select con valores de los productos cargados; Admin: Solo activos al toque
→ Sin botón Filtrar. Limpiar filtro vacía Buscar, pone Categoría y Etiqueta en Todas (Admin: Solo activos marcado) y recarga una vez
→ Empleado y Cliente: siempre solo activos
→ Cliente: la tabla no muestra la columna Etiquetas; hasta 15 productos por página y paso a la siguiente; columna Pedir e ícono de carrito

Flujo Reservas
Alta: Personas que vienen → Ambiente → cupo disponible → Fecha → Hora de llegada
→ El sistema guarda horaFin interna = hora de llegada + 90 minutos. El usuario no indica hasta qué hora.
→ Validación (tope del ambiente, franja interna no vencida, RN-06; 409 si no hay capacidad libre). Confirmada con pedido Cobrado vinculado no resta cupo.
→ Cobro completo del pedido del cliente (`POST /api/pagos`) puede vincular la reserva Confirmada del día y liberar cupo sin finalizarla
→ Confirmación
→ Edición de Confirmada (PUT; auto-exclusión de cupo; 409 si no alcanza)
→ Barrido: Confirmada con ahoraLocal >= Fecha+HoraFin (San Francisco, Córdoba) pasa a Finalizada; GET puede persistir
→ Cancelar o (staff) finalizar a mano una Confirmada vigente, con confirmación; si se rechaza, no cambia el estado
→ Staff: agenda del día (Fecha default hoy). Filtros en tiempo real de Fecha, Ambiente, Cliente y Hora desde (TIME civil BA, solape sin contacto de extremos; la UI no ofrece Hora hasta). Con Fecha y Hora desde, panel de ocupación por ambiente en tiempo real (disponibilidad). Sin Ver agenda. Limpiar filtros: hoy, Todos, Todos, Hora desde vacía. Sin fecha: aviso y tabla vacía, sin GET. Tras alta/edición, la agenda toma la fecha del formulario. En la tabla se muestra el horario de llegada.
→ Cliente: barra de consulta de cupo (Día, Horario de llegada, Ambiente, Personas) en tiempo real vía `GET /api/reservas/disponibilidad`; sin botón Filtrar ni Consultar. Falta día u horario: aviso y sin GET. En `/reservas` el listado muestra solo las propias Confirmadas vigentes y el horario de llegada; Ver historial abre `/reservas/historial` con todas. Nueva reserva copia día, horario, ambiente y personas si la barra está completa y válida.
→ Alta o edición también 409 si un evento Confirmado superpuesto deja el ambiente sin cupo

Flujo Eventos
Staff abre `/eventos` (Fecha default hoy, filtro Ambiente). Al cambiar Fecha o Ambiente se aplica en tiempo real. Sin Ver agenda. Limpiar filtros vuelve a hoy y Todos.
→ Alta: Personas que vienen → Ambiente → cupo disponible → Cliente → Fecha → Hora inicio → Hora fin
→ Hint: vienen N, tope del ambiente 100 y capacidad disponible.
→ Validación (tope 100, horaFin no cumplido, RN-06; 409 si no hay capacidad libre)
→ Confirmación (no crea fila en Reservas)
→ Edición de Confirmada (PUT; auto-exclusión de cupo; 409 si no alcanza)
→ Barrido: Confirmada con ahoraLocal >= Fecha+HoraFin (San Francisco, Córdoba) pasa a Finalizada
→ Cancelar o finalizar a mano una Confirmada vigente, con confirmación; si se rechaza, no cambia el estado
→ Cliente: sin ruta ni card; `/api/eventos` responde 403

Flujo Inventario
Alta de ítem (cantidad inicial obligatoria, stock mínimo no mayor que esa cantidad, proveedor obligatorio con opción Otro, precio de compra unitario obligatorio)
→ Stock (ítem con último precio de compra)
→ Alertas
→ Reposición (entrada: precio de compra obligatorio que pisa el último precio; selector sugiere el habitual activo; no actualiza el habitual)
→ Salida (sin precio de compra; no cambia el precio del ítem)
→ Consulta: búsqueda en tiempo real, filtro de unidad, filtro de proveedor, nombre del proveedor (habitual o última entrada) y precio de compra. Limpiar filtros restablece Buscar, Estado, Unidad y Proveedor
→ Baja lógica desde la fila (Desactivar con confirmación) o desde Activo en Editar ítem
→ Reactivación desde la fila (Activar con confirmación) o desde Activo en Editar ítem
→ Consulta Empleado: nombre del proveedor y precio de compra en Inventario

Flujo Promociones
Admin define tipo (Comida, Bebida, Picada o Comida y bebida), alcance (Cliente o General), cada cuántas compras cobradas se activa si el alcance es Cliente, nombre, texto y vigencia
→ En `/promociones` la pestaña Activas muestra solo las activas; la pestaña Todas, en la misma pantalla, lista activas e inactivas, de a 15 filas por página. Buscar, Vigencia y Estado filtran en tiempo real; Limpiar filtros restablece esos campos
→ Baja lógica sin borrar la fila; Dar de baja pide confirmación en un diálogo de la página
→ Si el administrador desactiva un producto del menú, las promociones que lo incluyen quedan inactivas. Una promoción activa sin comida activa también pasa a inactiva. Al reactivar el producto, las promociones inactivas vinculadas vuelven a activas si la vigencia incluye hoy y tienen al menos una comida activa; en `/promociones` la pestaña Activas las muestra de nuevo
→ El cliente abre Promociones: cuenta sus pedidos Cobrado, salón o para llevar
→ Si esa cantidad es múltiplo de las compras de la promoción y la vigencia incluye hoy, la ve y queda el vínculo
→ Entre múltiplos deja de verla; el vínculo anterior permanece
→ El total del pedido no cambia

Flujo Notificaciones
Campana arriba a la derecha en cualquier pantalla de Admin o Empleado, con conteo de no leídas
→ Bandeja propia
→ Búsqueda en tiempo real por título, mensaje o estado
→ Marcar leída o no leída; el estado queda visible y el conteo de la campana se actualiza

Flujo Reportes
Admin abre `/reportes` (fechas UTC; default 1.º del mes → hoy)
→ Pestañas Ventas / Caja / Nómina
→ Día (UTC) iguala Desde y Hasta y consulta; Desde/Hasta consultan en tiempo real; sin botón Consultar; Actualizar recarga
→ Limpiar filtros vacía fechas y Buscar empleado, pone Producto en Todos, no llama a la API y pide elegir rango
→ Falta fecha o Hasta < Desde: sin GET, datos vacíos y aviso
→ Ventas: totales por método, tabla diaria y ranking de productos de pedidos Cobrado por fecha de cobro; Select Producto (Todos, catálogo, filtro) recorta el ranking por productoId en el cliente
→ Caja: tabla de días de a 15 filas por página; Nómina: tabla de liquidaciones de a 15 filas por página
→ PDF/CSV del rango completo; deshabilitados si no hay reporte o el rango es inválido

Flujo Proveedores
Admin en Usuarios → misma lista, filtro Rol = Proveedor
→ Nuevo usuario → categoría Proveedor → alta de catálogo (`POST /api/proveedores`)
→ Ficha: consultar y editar nombre, contacto, teléfono, email, notas y Activo
→ Ficha (solo lectura): productos asociados por nombre (habitual o histórico de entradas)
→ Baja lógica desde la fila (Activar/Desactivar) o desde Activo en la Ficha
→ `/proveedores` redirige a `/usuarios?seccion=proveedores`
→ Empleado: `/proveedores` redirige a `/inventario`