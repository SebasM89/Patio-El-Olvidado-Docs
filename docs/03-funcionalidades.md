# Funcionalidades

## Administrador
- Gestionar usuarios (cuentas, personal, proveedores, horas y liquidaciones). Un solo botón Nuevo usuario da de alta cuentas y, con categoría Proveedor, el catálogo. La Ficha es el punto de consulta y edición de cada fila. La Ficha de personal calcula horas, tarifa y monto al elegir el período, sin botón Preview. La Ficha de proveedor lista los productos asociados por nombre, sin repetir datos de Inventario. Las cuentas Cliente se registran acá; la tabla muestra visitas e historial de consumo cuando hay ficha vinculada.
- Gestionar menú
- Gestionar pedidos (estados EnPreparacion, Listo, Entregado, Cobrado y Cancelado; el cobro completo pasa a Cobrado; listado con Desde/Hasta y hora opcional en Buenos Aires, filtro Producto, orden recientes/antiguos y Limpiar filtros; columna Pedido con mesa en Local y líneas; alta y edición Local eligen mesa del catálogo)
- Gestionar reservas (alta, edición de confirmadas, cancelar y finalizar)
- Gestionar caja
- Gestionar reportes (solo Admin; fechas UTC; Día, Desde/Hasta en tiempo real, Limpiar filtros; ranking de productos cobrados en Ventas; Select Producto con Todos)
- Gestionar promociones
- Gestionar inventario (alta con cantidad inicial, stock mínimo no mayor que esa cantidad, proveedor obligatorio con opción Otro y precio de compra unitario; cada entrada posterior actualiza el último precio de compra; en edición, si hay stock, el mínimo no puede ser mayor que la cantidad actual; el precio no se edita a mano; búsqueda en tiempo real por nombre, descripción o proveedor; filtro de unidad; filtro de proveedor; si no hay habitual se muestra el de la última entrada)
- Consultar notificaciones (búsqueda en tiempo real; marcar como leída o no leída; campana global con conteo)
- Consultar historia del restaurante
- Editar historia del restaurante

## Empleado
- Registrar horas
- Gestionar pedidos (estados EnPreparacion, Listo, Entregado, Cobrado y Cancelado; el cobro completo pasa a Cobrado; listado con Desde/Hasta y hora opcional en Buenos Aires, filtro Producto, orden recientes/antiguos y Limpiar filtros; columna Pedido con mesa en Local y líneas; alta y edición Local eligen mesa del catálogo)
- Gestionar reservas (alta, edición de confirmadas, cancelar y finalizar)
- Consultar saldo de horas
- Ver menú
- Consultar inventario (incluye el nombre del proveedor y el precio de compra; si no hay habitual, el de la última entrada)
- Consultar notificaciones (búsqueda en tiempo real; marcar como leída o no leída; campana global con conteo)
- Consultar historia del restaurante

## Cliente
- Ver menú
- Realizar pedidos (el cliente ve el estado Cobrado; el cobro lo realiza el personal; en `/pedidos` filtra Desde/Hasta con hora opcional, Producto y orden, y puede Limpiar filtros; ve la mesa en la columna Pedido y, si crea Local, elige mesa del catálogo)
- Reservar mesas (mesa y personas por separado; editar y cancelar las propias confirmadas)
- Consultar historial
- Ver promociones
- Consultar historia del restaurante