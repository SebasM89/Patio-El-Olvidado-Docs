<script setup lang="ts">
import { computed, onMounted } from 'vue'
import { useRouter } from 'vue-router'
import { useAuthStore } from '../stores/auth'
import { useNotificacionesStore } from '../stores/notificaciones'
import Button from 'primevue/button'
import MarcaLocal from '../components/MarcaLocal.vue'
import NotificacionCampana from '../components/NotificacionCampana.vue'
import CarritoCliente from '../components/CarritoCliente.vue'
import AvisoPromocionCliente from '../components/AvisoPromocionCliente.vue'

const auth = useAuthStore()
const avisos = useNotificacionesStore()
const router = useRouter()
const esStaff = computed(() => auth.rol === 'Admin' || auth.rol === 'Empleado')
const esAdmin = computed(() => auth.rol === 'Admin')
const esEmpleado = computed(() => auth.rol === 'Empleado')
const noLeidas = computed(() => (avisos.listo ? avisos.noLeidas : null))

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
        desc: 'Tipo y cada cuántas compras cobradas se activan',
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
    descripcion: 'Pedidos, reservas y carta',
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
        to: '/eventos',
        titulo: 'Eventos',
        desc: 'Personas y ambiente; el cupo es la capacidad libre',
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
    id: 'clientes',
    titulo: 'Clientes',
    descripcion: 'Alta de clientes',
    items: [
      {
        to: '/clientes',
        titulo: 'Clientes',
        desc: 'Registrar clientes para pedidos y reservas',
      },
    ],
  },
  {
    id: 'salon',
    titulo: 'Salón',
    descripcion: 'Pedidos, reservas y carta',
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
        to: '/eventos',
        titulo: 'Eventos',
        desc: 'Personas y ambiente; el cupo es la capacidad libre',
      },
      {
        to: '/menu',
        titulo: 'Gestión de menú',
        desc: 'Ver catálogo',
      },
    ],
  },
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

const gruposCliente = computed(() => [
  {
    id: 'salon',
    titulo: 'Salón',
    descripcion: 'Carta, pedidos y reservas',
    items: [
      {
        to: '/menu',
        titulo: 'Menú',
        desc: 'Ver catálogo, armar el carrito y pedir',
      },
      {
        to: '/pedidos',
        titulo: 'Pedidos',
        desc: 'Seguir, pagar y cancelar tus pedidos',
      },
      {
        to: '/reservas',
        titulo: 'Reservas',
        desc: 'Reservar por personas y ambiente, y cancelar tus turnos',
      },
    ],
  },
  {
    id: 'carta',
    titulo: 'Carta y avisos',
    descripcion: 'Promociones e historia',
    items: [
      {
        to: '/promociones',
        titulo: 'Promociones',
        desc: 'Las que se activaron por tus compras',
      },
      {
        to: '/historia',
        titulo: 'Historia',
        desc: 'Consultar la historia del restaurante',
      },
    ],
  },
  {
    id: 'cuenta',
    titulo: 'Mi cuenta',
    descripcion: 'Perfil, consumos y visitas',
    items: [
      {
        to: '/mi-perfil',
        titulo: 'Mi perfil',
        desc: 'Nombre, email, teléfono y contraseña',
      },
      {
        to: '/mi-historial',
        titulo: 'Mi historial',
        desc: 'Consultá tus consumos y visitas',
      },
    ],
  },
])

const esCliente = computed(() => auth.rol === 'Cliente')

const gruposPanel = computed(() => {
  if (esAdmin.value) return gruposAdmin.value
  if (esEmpleado.value) return gruposEmpleado.value
  if (esCliente.value) return gruposCliente.value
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
    :class="{
      'dashboard-admin': esAdmin,
      'dashboard-empleado': esEmpleado,
      'dashboard-cliente': esCliente,
    }"
  >
    <header class="dashboard-header">
      <div class="dashboard-brand">
        <MarcaLocal variante="marca" tamano="md" />
        <h1>Patio El Olvidado</h1>
      </div>
      <div class="dashboard-header-actions">
        <AvisoPromocionCliente v-if="esCliente" />
        <CarritoCliente v-if="esCliente" />
        <NotificacionCampana inline />
        <Button label="Cerrar sesión" class="dashboard-logout" @click="onLogout" />
      </div>
    </header>

    <section class="dashboard-body">
      <div v-if="gruposPanel" class="dashboard-groups">
        <section
          v-for="grupo in gruposPanel"
          :key="grupo.id"
          class="dashboard-group"
          :class="`dashboard-group-${grupo.id}`"
        >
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
                <span v-if="'badge' in item && item.badge" class="nav-badge">{{ item.badge }}</span>
              </span>
              <span class="nav-desc">{{ item.desc }}</span>
            </RouterLink>
          </nav>
        </section>
      </div>
    </section>
  </div>
</template>
