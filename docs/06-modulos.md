# Módulos

1. Autenticación
2. Usuarios (un solo botón Nuevo usuario; el Select de categoría incluye Proveedor solo en UI; si el rol es Empleado, la misma operación crea o vincula la ficha; alta de proveedor con `POST /api/proveedores`; Ficha como único punto de edición de cuenta, personal y proveedor; Ficha de personal con edición, fichaje, horas y liquidación, con preview automático al elegir el período; Ficha de proveedor con lista de productos asociados por nombre; fichas sin cuenta; resumen de actividad para Admin y Cliente dentro de la Ficha; catálogo de proveedores; visitas e historial de cuentas Cliente con ficha vinculada)
3. Menú (filtros en tiempo real por búsqueda, categoría y etiqueta; Categoría y Etiqueta son Select con valores de los productos cargados; Limpiar filtro; sin botón Filtrar)
4. Pedidos (EnPreparacion, Listo, Entregado, Cobrado, Cancelado; cobro completo → Cobrado, RN-17; Local asociado a mesa del catálogo, RN-19; columna Pedido con mesa y líneas; listado staff con Desde/Hasta y hora opcional BA, filtro Producto y orden recientes/antiguos; el Cliente ve solo su listado, sin filtros, sin columna # y sin editar)
5. Pagos (cobro completo persiste Cobrado; anulación Admin puede restaurar Listo o Entregado)
6. Clientes (API `/api/clientes` para pedidos, reservas e historial; la gestión Admin de cuentas Cliente, visitas e historial vive en Usuarios. `/clientes` redirige. El Empleado no gestiona clientes en UI)
7. Empleados (API `/api/empleados` y `/mis-horas`; la gestión Admin vive en Usuarios. Sin alta de fichas. Puesto = catálogo `GET /api/puestos`. `/empleados` redirige a `/usuarios`)
8. Caja (totales diarios UTC; listado de solo lectura de productos vendidos y ventas cobradas; PDF/CSV solo totales)
9. Reportes (Ventas, Caja y Nómina; ranking de productos vendidos cobrados; fechas UTC)
10. Reservas (alta y edición de Confirmada; personas y ambiente; cupo por capacidad del ambiente; RN-06; Admin agrega y edita mesas para pedidos; finalización automática al cumplir horaFin en hora de Buenos Aires; agenda staff con filtros en tiempo real de fecha, ambiente, cliente y horas; Ver agenda; Limpiar filtros)
11. Inventario (ítems, movimientos, alertas, proveedor habitual, precio de compra, filtro de unidad y filtro de proveedor; el Empleado consulta el nombre y el precio)
12. Proveedores (API `/api/proveedores` solo Admin, incluida la ficha `/ficha`; la gestión vive en Usuarios. `/proveedores` redirige)
13. Notificaciones (búsqueda en tiempo real; marcar leída o no leída; campana global con conteo)
14. Promociones (tipo Comida, Bebida, Picada o Comida y bebida; alcance Cliente o General; una o más comidas activas; las de cliente se activan cada X compras cobradas, salón o para llevar; el personal puede elegirlas en el pedido; sin descuento)
15. Historia del restaurante (RF-11 / RN-14)
16. Eventos (CU19 / RN-20; Admin y Empleado; personas y ambiente; cupo por capacidad del ambiente; RN-06 cruzada con reservas; el Cliente no opera)