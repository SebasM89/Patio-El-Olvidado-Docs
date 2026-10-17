Flujo General
Autenticación
→ (rama local) email + password → JWT
→ (rama Google) GIS id_token → validar → link o alta Cliente → JWT
→ Dashboard según rol

Flujo promoción de roles (RN-16)
Google primer login → siempre Cliente (+ ficha Clientes)
→ Admin edita Usuario y cambia RolId (Admin|Empleado)
→ misma TX: desvincular Clientes (UsuarioId null, Activo 0) y/o Empleados.UsuarioId null
→ revocar refresh tokens
→ no stub Empleados al promover; no auto-Cliente al democionar
→ último Admin activo no puede perder el rol

Flujo Pedidos
Menú
→ Pedido
→ Cocina
→ Pago
→ Caja

Flujo Empleados
Fichaje
→ Horas
→ Liquidación

Flujo Clientes
Registro
→ Historial
→ Fidelización

Flujo Reservas
Reserva
→ Validación
→ Confirmación

Flujo Inventario
Stock
→ Alertas
→ Proveedor
→ Reposición