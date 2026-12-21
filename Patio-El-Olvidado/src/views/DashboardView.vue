<script setup lang="ts">
import { computed, onMounted } from 'vue'
import { useRouter } from 'vue-router'
import { useAuthStore } from '../stores/auth'
import { useNotificacionesStore } from '../stores/notificaciones'
import Button from 'primevue/button'

const auth = useAuthStore()
const avisos = useNotificacionesStore()
const router = useRouter()
const esStaff = computed(() => auth.rol === 'Admin' || auth.rol === 'Empleado')
const esAdmin = computed(() => auth.rol === 'Admin')
const esEmpleado = computed(() => auth.rol === 'Empleado')
const noLeidas = computed(() => (avisos.listo ? avisos.noLeidas : null))

const rolLabel = computed(() => auth.rol ?? 'Sin rol')
const welcome = computed(() => {
  switch (auth.rol) {
    case 'Empleado':
      return 'Panel empleado'
    case 'Cliente':
      return 'Panel cliente'
    case 'Admin':
      return 'Panel administrador'
    default:
      return 'Dashboard'
  }
})

const conteoTexto = computed(() => {
  if (noLeidas.value === null) return 'Avisos de stock en alerta'
  return `Avisos de stock en alerta. Sin leer: ${noLeidas.value}`
})

const gruposAdmin = computed(() => [
  {
    id: 'admin',
    titulo: 'Administración',
    descripcion: 'Cuentas, personal y comunicación',
    items: [
      {
        to: '/usuarios',
        titulo: 'Usuarios',
        desc: 'Cuentas, personal, proveedores, horas y liquidaciones',
      },
      {
        to: '/promociones',
        titulo: 'Promociones',
        desc: 'Avisos con vigencia: alta, edición y baja',
      },
      {
        to: '/historia',
        titulo: 'Historia',
        desc: 'Consultar y editar la historia del restaurante',
      },
    ],
  },
  {
    id: 'stock',
    titulo: 'Abastecimiento',
    descripcion: 'Stock y alertas',
    items: [
      {
        to: '/inventario',
        titulo: 'Inventario',
        desc: 'Ítems, movimientos, proveedor habitual y alertas',
      },
      {
        to: '/notificaciones',
        titulo: 'Notificaciones',
        desc: conteoTexto.value,
        badge: noLeidas.value,
      },
    ],
  },
  {
    id: 'caja',
    titulo: 'Caja y reportes',
    descripcion: 'Cobros del día y consultas por rango',
    items: [
      {
        to: '/caja',
        titulo: 'Caja del día',
        desc: 'Totales, productos vendidos y ventas cobradas',
      },
      {
        to: '/reportes',
        titulo: 'Reportes',
        desc: 'Ventas, caja y nómina por rango',
      },
    ],
  },
  {
    id: 'salon',
    titulo: 'Salón',
    descripcion: 'Pedidos, mesas y carta',
    items: [
      {
        to: '/pedidos',
        titulo: 'Pedidos',
        desc: 'Gestionar pedidos local / para llevar y cobrar',
      },
      {
        to: '/reservas',
        titulo: 'Reservas',
        desc: 'Agenda del día, alta, cancelación y cierre',
      },
      {
        to: '/menu',
        titulo: 'Gestión de menú',
        desc: 'Ver catálogo y administrar productos',
      },
    ],
  },
])

const gruposEmpleado = computed(() => [
  {
    id: 'admin',
    titulo: 'Administración',
    descripcion: 'Comunicación del restaurante',
    items: [
      {
        to: '/historia',
        titulo: 'Historia',
        desc: 'Consultar la historia del restaurante',
      },
    ],
  },
  {
    id: 'stock',
    titulo: 'Abastecimiento',
    descripcion: 'Stock y alertas',
    items: [
      {
        to: '/inventario',
        titulo: 'Inventario',
        desc: 'Consulta de stock, proveedor y alertas',
      },
      {
        to: '/notificaciones',
        titulo: 'Notificaciones',
        desc: conteoTexto.value,
        badge: noLeidas.value,
      },
    ],
  },
  {
    id: 'caja',
    titulo: 'Caja y reportes',
    descripcion: 'Cobros del día',
    items: [
      {
        to: '/caja',
        titulo: 'Caja del día',
        desc: 'Totales, productos vendidos y ventas cobradas',
      },
    ],
  },
  {
    id: 'salon',
    titulo: 'Salón',
    descripcion: 'Pedidos, mesas y carta',
    items: [
      {
        to: '/pedidos',
        titulo: 'Pedidos',
        desc: 'Gestionar pedidos local / para llevar y cobrar',
      },
      {
        to: '/reservas',
        titulo: 'Reservas',
        desc: 'Agenda del día, alta, cancelación y cierre',
      },
      {
        to: '/menu',
        titulo: 'Gestión de menú',
        desc: 'Ver catálogo',
      },
    ],
  },
  {
    id: 'personal',
    titulo: 'Personal',
    descripcion: 'Horas propias',
    items: [
      {
        to: '/mis-horas',
        titulo: 'Mis horas',
        desc: 'Fichaje propio y saldo de horas',
      },
    ],
  },
])

const gruposPanel = computed(() => {
  if (esAdmin.value) return gruposAdmin.value
  if (esEmpleado.value) return gruposEmpleado.value
  return null
})

async function onLogout() {
  await auth.logout()
  await router.push('/login')
}

onMounted(() => {
  if (esStaff.value) void avisos.refresh()
})
</script>

<template>
  <div
    class="dashboard"
    :class="{ 'dashboard-admin': esAdmin, 'dashboard-empleado': esEmpleado }"
  >
    <header class="dashboard-header">
      <div>
        <h1>Patio El Olvidado</h1>
        <p>{{ welcome }}</p>
      </div>
      <Button label="Cerrar sesión" severity="secondary" @click="onLogout" />
    </header>

    <section class="dashboard-body">
      <p><strong>Usuario:</strong> {{ auth.usuario?.nombre }}</p>
      <p><strong>Email:</strong> {{ auth.usuario?.email }}</p>
      <p><strong>Rol:</strong> {{ rolLabel }}</p>

      <div v-if="gruposPanel" class="dashboard-groups">
        <section v-for="grupo in gruposPanel" :key="grupo.id" class="dashboard-group">
          <header class="dashboard-group-header">
            <h2>{{ grupo.titulo }}</h2>
            <p>{{ grupo.descripcion }}</p>
          </header>
          <nav class="dashboard-nav dashboard-nav-group">
            <RouterLink
              v-for="item in grupo.items"
              :key="item.to"
              :to="item.to"
              class="nav-card"
            >
              <span class="nav-title">
                {{ item.titulo }}
                <span v-if="item.badge" class="nav-badge">{{ item.badge }}</span>
              </span>
              <span class="nav-desc">{{ item.desc }}</span>
            </RouterLink>
          </nav>
        </section>
      </div>

      <nav v-else class="dashboard-nav">
        <RouterLink to="/menu" class="nav-card">
          <span class="nav-title">Gestión de menú</span>
          <span class="nav-desc">Ver catálogo</span>
        </RouterLink>
        <RouterLink to="/historia" class="nav-card">
          <span class="nav-title">Historia</span>
          <span class="nav-desc">Consultar la historia del restaurante</span>
        </RouterLink>
        <RouterLink to="/promociones" class="nav-card">
          <span class="nav-title">Promociones</span>
          <span class="nav-desc">Promociones vigentes hoy</span>
        </RouterLink>
        <RouterLink to="/pedidos" class="nav-card">
          <span class="nav-title">Pedidos</span>
          <span class="nav-desc">Crear y seguir tus pedidos</span>
        </RouterLink>
        <RouterLink to="/reservas" class="nav-card">
          <span class="nav-title">Reservas</span>
          <span class="nav-desc">Reservar una mesa y cancelar tus turnos</span>
        </RouterLink>
        <RouterLink to="/mi-historial" class="nav-card">
          <span class="nav-title">Mi historial</span>
          <span class="nav-desc">Consultá tus consumos y visitas</span>
        </RouterLink>
      </nav>

      <p class="hint">Módulos disponibles según tu rol.</p>
    </section>
  </div>
</template>
