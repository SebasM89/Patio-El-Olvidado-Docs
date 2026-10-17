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
CU04 Procesar pago
CU05 Gestionar clientes
CU06 Gestionar empleados
CU07 Gestionar caja
CU08 Reservar mesa
CU09 Consultar historial
CU10 Aplicar descuentos
CU11 Generar reportes
CU12 Gestionar inventario
CU13 Consultar notificaciones
CU14 Gestionar promociones
CU15 Ver promociones vigentes
CU16 Consultar historia del restaurante
CU17 Editar historia del restaurante