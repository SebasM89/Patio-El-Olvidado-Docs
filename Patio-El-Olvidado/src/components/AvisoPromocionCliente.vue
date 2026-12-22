<script setup lang="ts">
import { computed, onMounted, ref, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { useAuthStore } from '../stores/auth'
import { promocionService } from '../services/promocionService'
import type { Promocion } from '../types/promocion'

const VISTAS_PREFIX = 'peo_promos_vistas_'

const auth = useAuthStore()
const route = useRoute()
const router = useRouter()
const items = ref<Promocion[]>([])
const firmaVista = ref('')

const visibles = computed(() =>
  items.value.filter((item) => item.yaReclamada !== true && item.YaReclamada !== true),
)
const propias = computed(() => visibles.value.filter((item) => item.alcance !== 'General'))
const visible = computed(() => auth.rol === 'Cliente' && visibles.value.length > 0)
const firmaActual = computed(() =>
  visibles.value
    .map((item) => item.id)
    .slice()
    .sort((a, b) => a - b)
    .join(','),
)
const hayNovedad = computed(() => visibles.value.length > 0 && firmaActual.value !== firmaVista.value)
const badge = computed(() => {
  if (!hayNovedad.value) return ''
  return visibles.value.length > 99 ? '99+' : String(visibles.value.length)
})

function storageKey() {
  return `${VISTAS_PREFIX}${auth.usuario?.id ?? 'anon'}`
}

function leerVistas() {
  firmaVista.value = localStorage.getItem(storageKey()) ?? ''
}

function marcarVistas() {
  if (auth.rol !== 'Cliente' || !firmaActual.value) return
  localStorage.setItem(storageKey(), firmaActual.value)
  firmaVista.value = firmaActual.value
}

function nombres(lista: Promocion[]) {
  return lista.map((item) => item.nombre).filter(Boolean).join(', ')
}

function beneficioCorto(item: Promocion) {
  const comidas = (item.productos ?? []).map((p) => p.nombre).filter(Boolean)
  if (comidas.length === 1) return comidas[0]
  if (comidas.length > 1) return `${comidas[0]} +${comidas.length - 1}`
  return item.tipo || ''
}

function cueDe(item: Promocion) {
  const beneficio = beneficioCorto(item)
  return beneficio ? `${item.nombre} · ${beneficio}` : item.nombre
}

const cue = computed(() => {
  if (propias.value.length === 1) return cueDe(propias.value[0])
  if (propias.value.length > 1) return `${cueDe(propias.value[0])} +${propias.value.length - 1}`
  if (visibles.value.length === 1) return cueDe(visibles.value[0])
  if (visibles.value.length > 1) return `${cueDe(visibles.value[0])} +${visibles.value.length - 1}`
  return ''
})

const label = computed(() => {
  const partes: string[] = []
  if (propias.value.length === 1) {
    const item = propias.value[0]
    partes.push(`Tu promo: ${item.nombre}. ${item.tipo ? `Cortesía de ${item.tipo.toLowerCase()}` : 'Cortesía del menú'}`)
  } else if (propias.value.length > 1) {
    partes.push(`Tus promos: ${nombres(propias.value)}`)
  }
  if (hayNovedad.value) partes.push(`Sin revisar: ${visibles.value.length}`)
  return partes.join('. ') || 'Promociones disponibles'
})

async function cargar() {
  if (auth.rol !== 'Cliente') {
    items.value = []
    return
  }
  leerVistas()
  try {
    const { data } = await promocionService.list()
    items.value = data
  } catch {
    items.value = []
  }
  if (route.path === '/promociones') marcarVistas()
}

function abrir() {
  void router.push('/promociones')
}

watch(
  () => [auth.rol, auth.usuario?.id, route.fullPath] as const,
  () => {
    void cargar()
  },
)

onMounted(() => {
  void cargar()
})
</script>

<template>
  <button
    v-if="visible"
    type="button"
    class="promo-aviso-btn"
    :class="{ 'promo-aviso-btn-visto': !hayNovedad }"
    :aria-label="label"
    :title="label"
    @click="abrir"
  >
    <i class="pi pi-bell" aria-hidden="true" />
    <span class="promo-aviso-nombre">{{ cue }}</span>
    <span v-if="badge" class="promo-aviso-badge">{{ badge }}</span>
  </button>
</template>
