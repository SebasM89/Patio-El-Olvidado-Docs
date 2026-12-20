# ADR-Auth-Google-01 — Sign in with Google

## Estado
Aceptado

## Contexto
RF-01 requiere login con Google/Gmail además del login local. El sistema ya emite JWT propio (access + refresh). No se desea SMTP Gmail ni One-Tap en el MVP.

## Decisión
1. **Front:** Google Identity Services (botón oficial). Obtiene `credential` (`id_token`). Sin One-Tap.
2. **API:** `POST /api/auth/google` con `{ idToken }`. Valida con `Google.Apis.Auth` (`GoogleJsonWebSignature.ValidateAsync`), audience = `Google:ClientId`.
3. **Abstracción:** `IGoogleIdTokenValidator` (Application) + impl en Infrastructure para tests con mock.
4. **Sesión:** misma `AuthResponse` (JWT propio) que el login local.
5. **Identidad:** columnas `Usuarios.GoogleSub`, `Usuarios.AuthProvider` (`Local` | `Google` | `LocalAndGoogle`); `PasswordHash` nullable solo para Google puro.
6. **Alta / link (RN-15):**
   - Primer Google, email nuevo → auto-registro rol Cliente + `Clientes` (teléfono `"N/A"`).
   - Email local existente + `email_verified` → link (`GoogleSub`, `LocalAndGoogle` o `Google`); **conserva Rol**.
   - Admin/Empleado: sin auto-alta; solo link si ya existen.
7. **Errores:** `email_verified=false` o token inválido → 401; inactivo → 403.
8. **Login local / forgot:** `PasswordHash` null → 401; forgot-password no envía correo si `AuthProvider=Google` (mensaje genérico).
9. **RN-02:** no aplica a fallos de Google.
10. **Config:** `Google:ClientId` / env `Google__ClientId`; front `VITE_GOOGLE_CLIENT_ID`. Sin secretos en repo.

## Consecuencias
- Dependencia de Google Identity Services y paquete `Google.Apis.Auth`.
- Clientes nuevos pueden entrar sin contraseña local; recuperación de clave no aplica a Google-only.
- Vinculación por email verificado puede asociar una cuenta Google a un Admin/Empleado preexistente sin elevación de privilegios para emails nuevos.

## Addendum — Promoción de roles (ADR-Usuarios-Roles-01)

### Estado
Aceptado (complementa este ADR y RN-16).

### Contexto
Tras el primer login Google el usuario queda como Cliente con ficha `Clientes`. El staff necesita promover a Empleado/Admin sin que Auth eleve privilegios.

### Decisión
1. **D1:** `AuthService` / Google nunca modifica `RolId` hacia arriba; solo Usuarios (Admin) promociona.
2. **D3:** Al salir de Cliente → Admin|Empleado: misma transacción `Clientes.UsuarioId = null` y `Activo = 0` (no hard-delete).
3. **D4:** Al crear Usuario rol Empleado o promover a Empleado, si la cuenta no tiene ficha la misma transacción crea la ficha vinculada o vincula una ficha existente sin usuario. `PuestoId` de catálogo y `TarifaHora` > 0 son obligatorios. Si ya tiene ficha, se reutiliza. El módulo Empleados no crea fichas.
4. **D5:** Al cambiar de rol, la ficha de empleado sigue vinculada: `Empleados.UsuarioId` no se pone en null; no soft-delete del Empleado. `Empleados.UsuarioId` puede referenciar cualquier rol.
5. **D7:** Democión a Cliente: solo `RolId`; no auto-crear `Clientes`.
6. **D8:** Conservar bloqueo del último Admin activo.
7. **D10:** Cambio de rol revoca refresh tokens del usuario (como desactivación).

### Consecuencias
- `UsuarioService.CreateAsync` / `UpdateAsync` crean o vinculan la ficha Empleado, desvinculan la ficha Cliente al salir de Cliente (D3) y revocan tokens en el mismo `SaveChanges`. El cambio de rol no desvincula Empleados.
- Invariante docs/07: `Clientes.UsuarioId` solo hacia Usuarios rol Cliente; `Empleados.UsuarioId` puede apuntar a cualquier rol y se conserva al cambiar de rol.
- `/mis-horas` y `/api/empleados/me*` siguen solo para rol Empleado.
