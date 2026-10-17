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
- Registro
- Historial
- Fidelización
- Descuentos automáticos

# RF-06 Empleados
- Registro de horas
- Liquidaciones
- Tarifas

# RF-07 Caja
- Resumen diario
- Exportación PDF
- Exportación CSV

# RF-08 Inventario
- Alta de ítem (saldo 0; cantidad inicial como entrada)
- Consulta, búsqueda y filtros (activo, en alerta)
- Actualización de datos sin cambiar cantidad ni unidad
- Baja lógica
- Entradas y salidas de stock
- Catálogo de proveedores (alta, edición, baja lógica y consulta)
- Reposición: entrada de stock con proveedor opcional
- Alertas cuando el saldo es menor o igual al mínimo

# RF-09 Notificaciones
- Bandeja in-app de avisos de stock en alerta
- Consulta de las propias y conteo de no leídas
- Marcar un aviso propio como leído

# RF-10 Promociones
- Catálogo de avisos con vigencia
- Alta, edición y baja lógica (administrador)
- Consulta de activas vigentes (cliente)

# RF-11 Historia del restaurante
- Consulta de la única historia (administrador, empleado y cliente autenticados)
- Edición de título y texto (solo administrador)