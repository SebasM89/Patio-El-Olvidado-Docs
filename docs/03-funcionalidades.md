# Funcionalidades

## Administrador
- Gestionar usuarios (cuentas, personal, proveedores, horas y liquidaciones). Un solo botón Nuevo usuario da de alta cuentas y, con categoría Proveedor, el catálogo. La Ficha es el punto de consulta y edición de cada fila. La Ficha de personal calcula horas, tarifa y monto al elegir el período, sin botón Preview. La Ficha de proveedor lista los productos asociados por nombre, sin repetir datos de Inventario. Las cuentas Cliente se registran acá; la tabla muestra visitas e historial de consumo cuando hay ficha vinculada.
- Gestionar menú (filtros en tiempo real por búsqueda, categoría y etiqueta; Categoría y Etiqueta son Select con valores de los productos cargados; Solo activos; Limpiar filtro; sin botón Filtrar)
- Gestionar pedidos (estados EnPreparacion, Listo, Entregado, Cobrado y Cancelado; el cobro completo pasa a Cobrado; listado con Desde/Hasta y hora opcional en San Francisco, Córdoba, filtro Producto, orden recientes/antiguos y Limpiar filtros; columna Pedido con personas en Local y líneas; alta y edición Local piden cantidad de personas (1..100); alta y edición eligen la promoción vigente del cliente o una general, sin cambiar el total)
- Gestionar reservas (alta, edición de confirmadas, cancelar y finalizar con confirmación; agenda del día con filtros en tiempo real de fecha, ambiente, cliente y horas; Limpiar filtros; sin Ver agenda)
- Gestionar eventos (alta, edición de confirmadas, cancelar y finalizar con confirmación; agenda del día con filtros en tiempo real de fecha y Ambiente; Limpiar filtros; sin Ver agenda; personas y ambiente; el cupo es la capacidad libre del ambiente)
- Gestionar caja (totales del día UTC y, debajo, listado de solo lectura de productos vendidos y ventas cobradas; en `/caja` las ventas cobradas muestran hasta 5 ítems y Ver todo abre el listado completo de a 10; Admin y Empleado; se entra también desde Pedidos; sin filtros de producto ni método)
- Gestionar reportes (solo Admin; fechas UTC; Día, Desde/Hasta en tiempo real, Limpiar filtros; ranking de productos cobrados en Ventas; Select Producto con Todos; Caja y Nómina de a 15 filas por página)
- Gestionar promociones (tipo, una o más comidas activas, cada cuántas compras cobradas se activan, vigencia y baja lógica; no modifican el total)
- Gestionar inventario (alta con cantidad inicial, stock mínimo no mayor que esa cantidad, proveedor obligatorio con opción Otro y precio de compra unitario; cada entrada posterior actualiza el último precio de compra; en edición, si hay stock, el mínimo no puede ser mayor que la cantidad actual; el precio no se edita a mano; búsqueda en tiempo real por nombre, descripción o proveedor; filtro de unidad; filtro de proveedor; Limpiar filtros; si no hay habitual se muestra el de la última entrada; Desactivar y Activar desde Acciones con confirmación)
- Consultar notificaciones (búsqueda en tiempo real; marcar como leída o no leída; campana global con conteo)
- Consultar historia del restaurante
- Editar historia del restaurante

## Empleado
- El panel `/dashboard` muestra primero el grupo Clientes y después Salón (Pedidos, Reservas, Eventos y Gestión de menú)
- Registrar clientes en `/clientes` (nombre, teléfono y email opcional). La búsqueda por nombre, teléfono o email es en tiempo real, sin botón Buscar. Limpiar filtros vacía Buscar. La tabla muestra hasta 15 filas por página y paso a la siguiente. No crea cuenta de acceso; esa alta sigue en Usuarios, solo Admin
- Registrar horas
- Gestionar pedidos (estados EnPreparacion, Listo, Entregado, Cobrado y Cancelado; el cobro completo pasa a Cobrado; listado con Desde/Hasta y hora opcional en San Francisco, Córdoba, filtro Producto, orden recientes/antiguos y Limpiar filtros; columna Pedido con personas en Local y líneas; alta y edición Local piden cantidad de personas (1..100); alta y edición eligen la promoción vigente del cliente o una general, sin cambiar el total)
- Gestionar reservas (alta, edición de confirmadas, cancelar y finalizar con confirmación; agenda del día con filtros en tiempo real de fecha, ambiente, cliente y horas; Limpiar filtros; sin Ver agenda)
- Gestionar eventos (alta, edición de confirmadas, cancelar y finalizar con confirmación; agenda del día con filtros en tiempo real de fecha y Ambiente; Limpiar filtros; sin Ver agenda; personas y ambiente; el cupo es la capacidad libre del ambiente)
- Consultar saldo de horas
- Ver menú (filtros en tiempo real por búsqueda, categoría y etiqueta; Categoría y Etiqueta son Select con valores de los productos cargados; Limpiar filtro; sin Solo activos)
- Consultar inventario (incluye el nombre del proveedor y el precio de compra; si no hay habitual, el de la última entrada; Limpiar filtros)
- Consultar caja del día (totales y listado de solo lectura de productos vendidos y ventas cobradas; en `/caja` las ventas cobradas muestran hasta 5 ítems y Ver todo abre el listado completo de a 10; se entra desde Pedidos)
- Consultar notificaciones (búsqueda en tiempo real; marcar como leída o no leída; campana global con conteo)
- Consultar historia del restaurante

## Cliente
- El panel `/dashboard` agrupa Salón (Menú, Pedidos, Reservas), Carta y avisos (Promociones activas por sus compras, Historia) y Mi cuenta (Mi perfil, Mi historial)
- Gestionar perfil en `/mi-perfil` (`GET/PUT /api/auth/me`): nombre, email si la cuenta es Local, teléfono si hay ficha, y contraseña si tiene clave local
- Ver menú (filtros en tiempo real por búsqueda, categoría y etiqueta; Categoría y Etiqueta son Select con valores de los productos cargados; siempre solo activos; Limpiar filtro; la tabla no muestra la columna Etiquetas; columna Pedir con contador mínimo 1; ícono de carrito)
- Realizar pedidos (Nuevo pedido en `/pedidos` redirige a `/menu`; el carrito vive en sessionStorage; confirma sin pagar o paga el saldo completo; el cliente ve el estado Cobrado; en `/pedidos` no hay filtros ni columna #; no edita: cancela y crea de nuevo; ve las personas en la columna Pedido; si el pedido es Local, indica la cantidad de personas en el carrito)
- Pagar pedidos propios (desde el carrito o desde `/pedidos`; Efectivo, Tarjeta o Transferencia; saldo completo; sin división de cuenta)
- Reservar (personas y ambiente; el cupo es la capacidad libre del ambiente; barra de consulta de cupo en tiempo real por día, horario, ambiente y personas; editar y cancelar las propias confirmadas, con confirmación antes de cancelar; el listado sigue siendo solo las propias; sin barra de filtros de staff)
- Consultar historial en `/mi-historial` (sin columnas # ni Subtotal; visitas acumuladas destacadas)
- Ver promociones activas para su ficha (cada múltiplo de compras cobradas, en el salón o para llevar)
- Consultar historia del restaurante