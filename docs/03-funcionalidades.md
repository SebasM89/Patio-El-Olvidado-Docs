# Funcionalidades

## Administrador
- Gestionar usuarios (cuentas, personal, proveedores, horas y liquidaciones). Un solo botón Nuevo usuario da de alta cuentas y, con categoría Proveedor, el catálogo. La Ficha es el punto de consulta y edición de cada fila. La Ficha de personal calcula horas, tarifa y monto al elegir el período, sin botón Preview. La Ficha de proveedor lista los productos asociados por nombre, sin repetir datos de Inventario. Las cuentas Cliente se registran acá; la tabla muestra visitas e historial de consumo cuando hay ficha vinculada.
- Gestionar menú (filtros en tiempo real por búsqueda, categoría y etiqueta; Categoría y Etiqueta son Select con valores de los productos cargados; Solo activos; Limpiar filtro; sin botón Filtrar)
- Gestionar pedidos (estados EnPreparacion, Listo, Entregado, Cobrado y Cancelado; el cobro completo pasa a Cobrado; listado con Desde/Hasta y hora opcional en Buenos Aires, filtro Producto, orden recientes/antiguos y Limpiar filtros; columna Pedido con mesa en Local y líneas; alta y edición Local eligen mesa del catálogo; alta y edición eligen la promoción vigente del cliente o una general, sin cambiar el total)
- Gestionar reservas (alta, edición de confirmadas, cancelar y finalizar; agenda del día con filtros en tiempo real de fecha, ambiente, cliente y horas; Ver agenda; Limpiar filtros)
- Gestionar eventos (alta, edición de confirmadas, cancelar y finalizar; agenda del día con fecha y filtro Ambiente; personas y ambiente; el cupo es la capacidad libre del ambiente)
- Gestionar caja (totales del día UTC y, debajo, listado de solo lectura de productos vendidos y ventas cobradas; Admin y Empleado; se entra también desde Pedidos; sin filtros de producto ni método)
- Gestionar reportes (solo Admin; fechas UTC; Día, Desde/Hasta en tiempo real, Limpiar filtros; ranking de productos cobrados en Ventas; Select Producto con Todos)
- Gestionar promociones (tipo, una o más comidas activas, cada cuántas compras cobradas se activan, vigencia y baja lógica; no modifican el total)
- Gestionar inventario (alta con cantidad inicial, stock mínimo no mayor que esa cantidad, proveedor obligatorio con opción Otro y precio de compra unitario; cada entrada posterior actualiza el último precio de compra; en edición, si hay stock, el mínimo no puede ser mayor que la cantidad actual; el precio no se edita a mano; búsqueda en tiempo real por nombre, descripción o proveedor; filtro de unidad; filtro de proveedor; si no hay habitual se muestra el de la última entrada)
- Consultar notificaciones (búsqueda en tiempo real; marcar como leída o no leída; campana global con conteo)
- Consultar historia del restaurante
- Editar historia del restaurante

## Empleado
- Registrar horas
- Gestionar pedidos (estados EnPreparacion, Listo, Entregado, Cobrado y Cancelado; el cobro completo pasa a Cobrado; listado con Desde/Hasta y hora opcional en Buenos Aires, filtro Producto, orden recientes/antiguos y Limpiar filtros; columna Pedido con mesa en Local y líneas; alta y edición Local eligen mesa del catálogo; alta y edición eligen la promoción vigente del cliente o una general, sin cambiar el total)
- Gestionar reservas (alta, edición de confirmadas, cancelar y finalizar; agenda del día con filtros en tiempo real de fecha, ambiente, cliente y horas; Ver agenda; Limpiar filtros)
- Gestionar eventos (alta, edición de confirmadas, cancelar y finalizar; agenda del día con fecha y filtro Ambiente; personas y ambiente; el cupo es la capacidad libre del ambiente)
- Consultar saldo de horas
- Ver menú (filtros en tiempo real por búsqueda, categoría y etiqueta; Categoría y Etiqueta son Select con valores de los productos cargados; Limpiar filtro; sin Solo activos)
- Consultar inventario (incluye el nombre del proveedor y el precio de compra; si no hay habitual, el de la última entrada)
- Consultar caja del día (totales y listado de solo lectura de productos vendidos y ventas cobradas; se entra desde Pedidos)
- Consultar notificaciones (búsqueda en tiempo real; marcar como leída o no leída; campana global con conteo)
- Consultar historia del restaurante

## Cliente
- El panel `/dashboard` agrupa Salón (Menú, Pedidos, Reservas), Carta y avisos (Promociones activas por sus compras, Historia) y Mi cuenta (Mi perfil, Mi historial)
- Gestionar perfil en `/mi-perfil` (`GET/PUT /api/auth/me`): nombre, email si la cuenta es Local, teléfono si hay ficha, y contraseña si tiene clave local
- Ver menú (filtros en tiempo real por búsqueda, categoría y etiqueta; Categoría y Etiqueta son Select con valores de los productos cargados; siempre solo activos; Limpiar filtro)
- Realizar pedidos (el cliente ve el estado Cobrado; el cobro lo realiza el personal; en `/pedidos` no hay filtros ni columna #; no edita: cancela y crea de nuevo; ve la mesa en la columna Pedido y, si crea Local, elige mesa del catálogo)
- Reservar (personas y ambiente; el cupo es la capacidad libre del ambiente; editar y cancelar las propias confirmadas; sin barra de filtros de staff)
- Consultar historial en `/mi-historial` (sin columnas # ni Subtotal; visitas acumuladas destacadas)
- Ver promociones activas para su ficha (cada múltiplo de compras cobradas, en el salón o para llevar)
- Consultar historia del restaurante