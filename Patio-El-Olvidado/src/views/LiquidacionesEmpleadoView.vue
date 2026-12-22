<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import { useRoute } from 'vue-router'
import { empleadoService } from '../services/empleadoService'
import type { Empleado, Liquidacion } from '../types/empleado'
import { formatFechaHora } from '../utils/fechaHora'
import Message from 'primevue/message'
import TablaListado from '../components/TablaListado.vue'
import Column from 'primevue/column'
import EncabezadoPagina from '../components/EncabezadoPagina.vue'

const route = useRoute()
const empleado = ref<Empleado | null>(null)
const liquidaciones = ref<Liquidacion[]>([])
const loading = ref(false)
const error = ref<string | null>(null)

const empleadoId = computed(() => Number(route.params.id))
const titulo = computed(() =>
  empleado.value ? `Liquidaciones — ${empleado.value.nombre}` : 'Liquidaciones',
)

function money(n: number) {
  return Number(n).toLocaleString('es-AR', { style: 'currency', currency: 'ARS' })
}

function hours(n: number | null | undefined) {
  if (n == null) return '—'
  return Number(n).toLocaleString('es-AR', { maximumFractionDigits: 4 })
}

function formatFechaHoraLocal(value: string | null) {
  return formatFechaHora(value)
}

async function load() {
  if (!Number.isInteger(empleadoId.value) || empleadoId.value <= 0) {
    error.value = 'La ficha de personal no es válida.'
    return
  }
  loading.value = true
  error.value = null
  try {
    const [emp, lista] = await Promise.all([
      empleadoService.getById(empleadoId.value),
      empleadoService.listLiquidaciones(empleadoId.value),
    ])
    empleado.value = emp.data
    liquidaciones.value = lista.data
  } catch (e: unknown) {
    error.value =
      (e as { response?: { data?: { message?: string } } })?.response?.data?.message ??
      'No se pudieron cargar las liquidaciones.'
  } finally {
    loading.value = false
  }
}

onMounted(load)
</script>

<template>
  <div class="menu-page">
    <EncabezadoPagina :titulo="titulo">
      <RouterLink to="/usuarios" class="back-link">← Usuarios</RouterLink>
    </EncabezadoPagina>

    <Message v-if="error" severity="error" :closable="true" @close="error = null">{{ error }}</Message>

    <TablaListado :value="liquidaciones" :loading="loading" data-key="id" :rows="15">
      <Column header="Período">
        <template #body="{ data }">{{ data.periodoDesde }} → {{ data.periodoHasta }}</template>
      </Column>
      <Column header="Horas">
        <template #body="{ data }">{{ hours(data.horas) }}</template>
      </Column>
      <Column header="Monto">
        <template #body="{ data }">{{ money(data.monto) }}</template>
      </Column>
      <Column header="Generada">
        <template #body="{ data }">{{ formatFechaHoraLocal(data.generadaEnUtc) }}</template>
      </Column>
      <template #empty>Sin liquidaciones.</template>
    </TablaListado>
  </div>
</template>