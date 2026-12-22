# Objetivos

## Objetivo General
Digitalizar y automatizar las operaciones del restaurante Patio El Olvidado mediante un sistema web integral (menú, pedidos, pagos, clientes, personal, caja, reservas, eventos, inventario, promociones e historia del local).

## Objetivos Específicos

### Autenticación
- Roles Admin, Empleado y Cliente con permisos diferenciados (RN-01, RN-16)
- Login con email y contraseña; bloqueo tras 3 intentos fallidos (RN-02)
- Sign in with Google opcional para clientes (RF-01, ADR Auth Google)
- Recuperación de contraseña (cuentas locales)

### Menú
- ABM de productos (Admin): nombre, descripción, precio, categoría, imagen, etiquetas y baja lógica
- Consulta y filtros en tiempo real para staff y clientes; carrito del cliente en `/menu`
- Imágenes de carta en `/fotos/menu/` cuando `Producto.imagen` es una URL válida

### Pedidos y pagos
- Pedidos Local (personas 1..100, sin mesa en UI) y Para llevar
- Estados cocina y cobro; cobro completo → Cobrado (RN-17); cancelación automática a las 2 h en En preparación/Listo (RN-21)
- Pagos efectivo, tarjeta y transferencia; caja actualizada (RN-08)

### Clientes y fidelización
- Fichas en `/clientes` (Empleado) y cuentas Cliente en `/usuarios` (Admin)
- Historial de consumo y visitas; descuento automático en la quinta visita (RN-05, CU10)
- Promociones por compras cobradas: pedido aparte con descuento sobre productos incluidos; cada promoción se reclama una sola vez por cliente mientras el pedido de reclamo no esté Cancelado (RN-13)

### Personal
- Fichas de empleado vinculadas a Usuarios (sin pantalla «Empleados» aparte)
- Fichaje asistido, carga manual (Admin), liquidación por período (CU06)

### Reservas y eventos
- Reservas por **personas** y **ambiente**; cupo por capacidad del ambiente (100), pico concurrente (RN-06)
- Eventos confirmados consumen el mismo cupo; agenda staff con Confirmadas vigentes e historial

### Inventario y proveedores
- Ítems de stock, movimientos, alertas de mínimo (RN-12)
- Proveedores en Usuarios; precio de compra en entradas (RN-11)

### Caja y reportes
- Caja del día (UTC) y reportes Ventas / Caja / Nómina (Admin)

### Experiencia del cliente
- Perfil, menú, pedidos, reservas con consulta de cupo, promociones, historia del restaurante

### Fuera del alcance del MVP
- App móvil nativa, facturación AFIP, delivery externo (ver `02-alcance.md`)