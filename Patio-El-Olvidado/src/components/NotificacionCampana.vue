<script setup lang="ts">
import { computed, onMounted, onUnmounted, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { useAuthStore } from '../stores/auth'
import { useNotificacionesStore } from '../stores/notificaciones'

const auth = useAuthStore()
const avisos = useNotificacionesStore()
const route = useRoute()
const router = useRouter()

const visible = computed(() => {
  if (!auth.isAuthenticated || !avisos.esStaff) return false
  return route.meta.public !== true
})

const badge = computed(() => {
  if (avisos.noLeidas <= 0) return ''
  return avisos.noLeidas > 99 ? '99+' : String(avisos.noLeidas)
})

const label = computed(() => {
  if (avisos.noLeidas <= 0) return 'Notificaciones'
  return `Notificaciones. Sin leer: ${avisos.noLeidas}`
})

function sync() {
  if (visible.value) avisos.start()
  else avisos.stop()
}

function abrir() {
  void router.push('/notificaciones')
}

watch(visible, sync)
watch(
  () => route.fullPath,
  () => {
    if (visible.value) void avisos.refresh()
  },
)

onMounted(sync)
onUnmounted(() => avisos.stop())
</script>

<template>
  <button
    v-if="visible"
    type="button"
    class="notif-bell"
    :aria-label="label"
    :title="label"
    @click="abrir"
  >
    <i class="pi pi-bell" aria-hidden="true" />
    <span v-if="badge" class="notif-bell-badge">{{ badge }}</span>
  </button>
</template>
