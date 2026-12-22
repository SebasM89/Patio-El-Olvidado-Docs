<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import { useRoute } from 'vue-router'
import { empleadoService } from '../services/empleadoService'
import type { Empleado, Fichaje } from '../types/empleado'
import { formatFechaHora } from '../utils/fechaHora'
import Message from 'primevue/message'
import TablaListado from '../components/TablaListado.vue'
import Column from 'primevue/column'
import EncabezadoPagina from '../components/EncabezadoPagina.vue'

const route = useRoute()
const empleado = ref<Empleado | null>(null)
const fichajes = ref<Fichaje[]>([])
const loading = ref(false)
const error = ref<string | null>(null)

const empleadoId = computed(() => Number(route.params.id))
const titulo = computed(() =>
  empleado.value ? `Fichajes — ${empleado.value.nombre}` : 'Fichajes',
)

function hours(n: number | null | undefined) {
  if (n == null) return '—'
  return Number(n).toLocaleString('es-AR', { maximumFractionDigits: 4 })
}

function esManual(f: Fichaje) {
  return f.tipo === 'Manual'
}

function formatFechaHoraLocal(value: string | null) {
  return formatFechaHora(value)
}

function formatFechaCivil(value: string) {
  if (!value) return '—'
  const [y, m, d] = value.slice(0, 10).split('-').map(Number)
  if (!y || !m || !d) return value
  return new Date(y, m - 1, d).toLocaleDateString('es-AR')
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
      empleadoService.listFichajes(empleadoId.value),
    ])
    empleado.value = emp.data
    fichajes.value = lista.data
  } catch (e: unknown) {
    error.value =
      (e as { response?: { data?: { message?: string } } })?.response?.data?.message ??
      'No se pudieron cargar los fichajes.'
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

    <TablaListado :value="fichajes" :loading="loading" data-key="id" :rows="15">
      <Column header="Entrada">
        <template #body="{ data }">
          {{ esManual(data) ? 'Carga manual' : formatFechaHoraLocal(data.entradaUtc) }}
        </template>
      </Column>
      <Column header="Salida">
        <template #body="{ data }">
          <template v-if="esManual(data)">
            {{ formatFechaCivil(data.entradaUtc) }} · {{ hours(data.horas) }} h
          </template>
          <template v-else>
            {{ data.salidaUtc ? formatFechaHoraLocal(data.salidaUtc) : 'Abierto' }}
          </template>
        </template>
      </Column>
      <Column header="Horas">
        <template #body="{ data }">{{ hours(data.horas) }}</template>
      </Column>
      <template #empty>Sin fichajes.</template>
    </TablaListado>
  </div>
</template>
