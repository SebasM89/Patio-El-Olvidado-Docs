<script setup lang="ts">
import { watch } from 'vue'
import { RouterView, useRoute } from 'vue-router'
import { useAuthStore } from './stores/auth'

const route = useRoute()
const auth = useAuthStore()

function grupoDeRuta(path: string, rol: string | null): string | null {
  const key = path.split('/')[1] ?? ''
  if (!key) return null

  if (rol === 'Cliente') {
    if (key === 'menu' || key === 'pedidos' || key === 'reservas') return 'salon'
    if (key === 'promociones' || key === 'historia') return 'carta'
    if (key === 'mi-perfil' || key === 'mi-historial') return 'cuenta'
    return null
  }

  if (rol === 'Empleado') {
    if (key === 'clientes') return 'clientes'
    if (key === 'pedidos' || key === 'reservas' || key === 'eventos' || key === 'menu') return 'salon'
    if (key === 'historia') return 'admin'
    if (key === 'inventario' || key === 'notificaciones') return 'stock'
    if (key === 'caja') return 'caja'
    if (key === 'mis-horas') return 'personal'
    return null
  }

  if (key === 'usuarios' || key === 'promociones' || key === 'historia') return 'admin'
  if (key === 'inventario' || key === 'notificaciones') return 'stock'
  if (key === 'caja' || key === 'reportes') return 'caja'
  if (key === 'pedidos' || key === 'reservas' || key === 'eventos' || key === 'menu') return 'salon'
  return null
}

watch(
  () => [route.path, auth.rol] as const,
  ([path, rol]) => {
    const grupo = grupoDeRuta(path, rol)
    if (grupo) document.body.dataset.modulo = grupo
    else delete document.body.dataset.modulo
  },
  { immediate: true },
)
</script>

<template>
  <RouterView />
</template>
