import { defineStore } from 'pinia'
import { computed, ref } from 'vue'
import { notificacionService } from '../services/notificacionService'
import { useAuthStore } from './auth'

const POLL_MS = 5000

export const useNotificacionesStore = defineStore('notificaciones', () => {
  const noLeidas = ref(0)
  const listo = ref(false)
  let timer: ReturnType<typeof setInterval> | null = null
  let watching = false

  const esStaff = computed(() => {
    const rol = useAuthStore().rol
    return rol === 'Admin' || rol === 'Empleado'
  })

  async function refresh() {
    if (!esStaff.value) {
      noLeidas.value = 0
      listo.value = false
      return
    }
    try {
      const { data } = await notificacionService.conteo()
      noLeidas.value = data.cantidad
      listo.value = true
    } catch {
      listo.value = false
    }
  }

  function start() {
    if (watching) return
    watching = true
    void refresh()
    timer = setInterval(() => {
      void refresh()
    }, POLL_MS)
    document.addEventListener('visibilitychange', onVisible)
  }

  function stop() {
    watching = false
    if (timer) {
      clearInterval(timer)
      timer = null
    }
    document.removeEventListener('visibilitychange', onVisible)
    noLeidas.value = 0
    listo.value = false
  }

  function onVisible() {
    if (document.visibilityState === 'visible') void refresh()
  }

  return { noLeidas, listo, esStaff, refresh, start, stop }
})
