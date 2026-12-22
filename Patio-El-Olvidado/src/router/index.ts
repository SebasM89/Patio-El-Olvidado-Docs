import { createRouter, createWebHistory } from 'vue-router'
import { useAuthStore } from '../stores/auth'

const router = createRouter({
  history: createWebHistory(),
  routes: [
    {
      path: '/',
      redirect: '/login',
    },
    {
      path: '/login',
      name: 'login',
      component: () => import('../views/LoginView.vue'),
      meta: { public: true },
    },
    {
      path: '/forgot-password',
      name: 'forgot-password',
      component: () => import('../views/ForgotPasswordView.vue'),
      meta: { public: true },
    },
    {
      path: '/reset-password',
      name: 'reset-password',
      component: () => import('../views/ResetPasswordView.vue'),
      meta: { public: true },
    },
    {
      path: '/dashboard',
      name: 'dashboard',
      component: () => import('../views/DashboardView.vue'),
      meta: { requiresAuth: true },
    },
    {
      path: '/menu',
      name: 'menu',
      component: () => import('../views/MenuView.vue'),
      meta: {
        requiresAuth: true,
        roles: ['Admin', 'Empleado', 'Cliente'],
      },
    },
    {
      path: '/promociones',
      name: 'promociones',
      component: () => import('../views/PromocionesView.vue'),
      meta: {
        requiresAuth: true,
        roles: ['Admin', 'Cliente'],
      },
    },
    {
      path: '/pedidos',
      name: 'pedidos',
      component: () => import('../views/PedidosView.vue'),
      meta: {
        requiresAuth: true,
        roles: ['Admin', 'Empleado', 'Cliente'],
      },
    },
    {
      path: '/pedidos/historial',
      name: 'pedidos-historial',
      component: () => import('../views/PedidosView.vue'),
      meta: {
        requiresAuth: true,
        roles: ['Cliente'],
      },
    },
    {
      path: '/reservas',
      name: 'reservas',
      component: () => import('../views/ReservasView.vue'),
      meta: {
        requiresAuth: true,
        roles: ['Admin', 'Empleado', 'Cliente'],
      },
    },
    {
      path: '/reservas/historial',
      name: 'reservas-historial',
      component: () => import('../views/ReservasView.vue'),
      meta: {
        requiresAuth: true,
        roles: ['Admin', 'Empleado', 'Cliente'],
      },
    },
    {
      path: '/eventos',
      name: 'eventos',
      component: () => import('../views/EventosView.vue'),
      meta: {
        requiresAuth: true,
        roles: ['Admin', 'Empleado'],
      },
    },
    {
      path: '/caja',
      name: 'caja',
      component: () => import('../views/CajaView.vue'),
      meta: {
        requiresAuth: true,
        roles: ['Admin', 'Empleado'],
      },
    },
    {
      path: '/caja/ventas',
      name: 'caja-ventas',
      component: () => import('../views/CajaVentasView.vue'),
      meta: {
        requiresAuth: true,
        roles: ['Admin', 'Empleado'],
      },
    },
    {
      path: '/clientes',
      name: 'clientes',
      component: () => import('../views/ClientesView.vue'),
      meta: {
        requiresAuth: true,
        roles: ['Admin', 'Empleado'],
      },
      beforeEnter: () => {
        const auth = useAuthStore()
        if (auth.rol === 'Admin') return { path: '/usuarios', query: { seccion: 'clientes' } }
        return true
      },
    },
    {
      path: '/empleados',
      name: 'empleados',
      redirect: () => {
        const auth = useAuthStore()
        return auth.rol === 'Admin' ? '/usuarios' : '/dashboard'
      },
      meta: {
        requiresAuth: true,
      },
    },
    {
      path: '/usuarios',
      name: 'usuarios',
      component: () => import('../views/UsuariosView.vue'),
      meta: {
        requiresAuth: true,
        roles: ['Admin'],
      },
    },
    {
      path: '/usuarios/empleados/:id/fichajes',
      name: 'fichajes-empleado',
      component: () => import('../views/FichajesEmpleadoView.vue'),
      meta: {
        requiresAuth: true,
        roles: ['Admin'],
      },
    },
    {
      path: '/usuarios/empleados/:id/liquidaciones',
      name: 'liquidaciones-empleado',
      component: () => import('../views/LiquidacionesEmpleadoView.vue'),
      meta: {
        requiresAuth: true,
        roles: ['Admin'],
      },
    },
    {
      path: '/inventario',
      name: 'inventario',
      component: () => import('../views/InventarioView.vue'),
      meta: {
        requiresAuth: true,
        roles: ['Admin', 'Empleado'],
      },
    },
    {
      path: '/proveedores',
      name: 'proveedores',
      redirect: () => {
        const auth = useAuthStore()
        if (auth.rol === 'Admin') return { path: '/usuarios', query: { seccion: 'proveedores' } }
        if (auth.rol === 'Empleado') return '/inventario'
        return '/dashboard'
      },
      meta: {
        requiresAuth: true,
      },
    },
    {
      path: '/notificaciones',
      name: 'notificaciones',
      component: () => import('../views/NotificacionesView.vue'),
      meta: {
        requiresAuth: true,
        roles: ['Admin', 'Empleado'],
      },
    },
    {
      path: '/reportes',
      name: 'reportes',
      component: () => import('../views/ReportesView.vue'),
      meta: {
        requiresAuth: true,
        roles: ['Admin'],
      },
    },
    {
      path: '/mis-horas',
      name: 'mis-horas',
      component: () => import('../views/MisHorasView.vue'),
      meta: {
        requiresAuth: true,
        roles: ['Empleado'],
      },
    },
    {
      path: '/historia',
      name: 'historia',
      component: () => import('../views/HistoriaView.vue'),
      meta: {
        requiresAuth: true,
        roles: ['Admin', 'Empleado', 'Cliente'],
      },
    },
    {
      path: '/mi-historial',
      name: 'mi-historial',
      component: () => import('../views/MiHistorialView.vue'),
      meta: {
        requiresAuth: true,
        roles: ['Cliente'],
      },
    },
    {
      path: '/mi-perfil',
      name: 'mi-perfil',
      component: () => import('../views/MiPerfilView.vue'),
      meta: {
        requiresAuth: true,
        roles: ['Cliente'],
      },
    },
  ],
})

/** RN-01: un usuario debe autenticarse para operar */
router.beforeEach((to) => {
  const auth = useAuthStore()
  if (to.meta.public) {
    if (auth.isAuthenticated && (to.name === 'login' || to.name === 'forgot-password')) {
      return { name: 'dashboard' }
    }
    return true
  }

  if (to.meta.requiresAuth && !auth.isAuthenticated) {
    return { name: 'login', query: { redirect: to.fullPath } }
  }

  const roles = to.meta.roles as string[] | undefined
  if (roles?.length && auth.rol && !roles.includes(auth.rol)) {
    return { name: 'dashboard' }
  }

  return true
})

export default router
