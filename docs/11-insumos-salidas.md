Entradas
- Usuarios (alta: categoría Admin/Empleado/Cliente o Proveedor. Cuentas: nombre, email, password, rol; si el rol es Empleado: puesto, tarifa y teléfono. Proveedor: nombre, contacto, teléfono, email opcional, notas, activo; sin password ni RolId. Ficha de cuenta: nombre, email, password opcional, rol; estado y último acceso solo lectura. Ficha de personal ligada: puestoId, teléfono, tarifa, activo, fichaje, carga manual y liquidación; el nombre es el de la cuenta; el preview de liquidación se completa al elegir Desde y Hasta. Ficha sin cuenta: Nombre, puestoId, teléfono, tarifa, activo, fichaje, carga manual y liquidación. Proveedores: nombre, contacto, teléfono, email, notas, activo. Tabla: visitas e historial de cuentas con ficha Cliente vinculada)
- Inventario (ítem: nombre, descripción, unidad, cantidad inicial obligatoria mayor a cero, mínimo obligatorio mayor a cero y no mayor que la cantidad inicial, precioCompra obligatorio mayor a cero en el alta; en edición, si hay stock, el mínimo no puede ser mayor que la cantidad actual; activo, proveedorId obligatorio en el alta, con opción Otro; PUT sin precioCompra; consulta: q, activo, unidad, proveedorId; movimiento: tipo, cantidad, motivo, proveedorId opcional en entrada, precioCompra obligatorio en entrada y omitido o null en salida)
- Productos (consulta: q, categoria, etiqueta, soloActivos; en `/menu` filtros en tiempo real, Categoría y Etiqueta en Select con valores de productos cargados, y Limpiar filtro)
- Pedidos (tipo, cliente, detalles; mesaId opcional en body — Local exige mesa del catálogo, ParaLlevar no envía mesa; cambio de estado Listo | Entregado | Cancelado; filtro por estado incluye Cobrado; Desde/Hasta con hora opcional en America/Argentina/Buenos_Aires; filtro productoId; orden recientes|antiguos; Limpiar filtros)
- Pagos (pedido Listo o Entregado, método, monto; anulación solo Admin)
- Clientes
- Empleados (edición de ficha existente desde Usuarios; puestoId de catálogo)
- Puestos (catálogo de solo lectura)
- Reservas (alta/edición: ambienteId, fecha, horaInicio, horaFin, personas, clienteId; agenda staff: fecha, ambienteId, clienteId, horaDesde, horaHasta en TIME civil BA; Limpiar filtros)
- Promociones (alta/edición: nombre, descripcion, tipo Comida|Bebida|Picada|Comida y bebida, alcance Cliente|General, comprasCada entero mayor o igual a 1, vigenteDesde, vigenteHasta; activo en edición)
- Pedido del personal: promocionId opcional, vigente y disponible para el cliente o general

Salidas
- Menú (listado filtrable en tiempo real; Categoría y Etiqueta en Select con valores de productos cargados; Limpiar filtro)
- Comprobantes
- Reportes (Desde/Hasta/Día UTC; Limpiar filtros; ranking de productos cobrados en Ventas; Select Producto con Todos; PDF/CSV del rango completo)
- Caja diaria (totales por método; `productos[]` y `ventas[]` de pedidos Cobrado del día UTC; PDF/CSV solo totales)
- Historial de clientes (Admin en Usuarios si hay `clienteId`; Cliente en `/mi-historial` sin columnas # ni Subtotal; visitas acumuladas destacadas)
- Promociones del cliente: solo las activas por múltiplo de pedidos Cobrado; vínculo en ClientePromociones; sin cambio de importe
- Perfil de Cliente (`GET/PUT /api/auth/me`; UI `/mi-perfil`)
- Liquidaciones
- Catálogo de puestos
- Estadísticas
- Resumen de actividad por usuario (Admin y Cliente; pedidos con recuento Cobrado)
- Pedidos con estado Cobrado tras cobro completo; `PedidoDto` sin `estadoAntesDeCobrado`; `mesaId` y `mesaNumero` (null si no hay mesa); columna Pedido en `/pedidos`; listado filtrable por producto y ordenable por fecha de creación
- Listado de Usuarios con visitas de ficha Cliente vinculada (`clienteId`, `visitas`; null si no hay ficha)
- Ficha de cuenta, de personal y de proveedor (Usuarios). La ficha de proveedor lista los productos asociados por nombre, sin repetir datos de Inventario.
- Catálogo de proveedores (Usuarios, solo Admin)
- Inventario con cantidad actual, precio de compra (último precio unitario; null si es histórico), proveedor habitual (id, nombre y si está activo), fallback de última entrada e historial de movimientos con cantidad adquirida y precio de compra de cada entrada