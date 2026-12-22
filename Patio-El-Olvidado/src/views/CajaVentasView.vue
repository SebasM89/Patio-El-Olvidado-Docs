<script setup lang="ts">
import { computed, onMounted, ref, watch } from 'vue'
import { useRoute } from 'vue-router'
import { cajaService } from '../services/cajaService'
import type { CajaVentaCobrada } from '../types/pago'
import { formatFechaHora } from '../utils/fechaHora'
import Message from 'primevue/message'
import Column from 'primevue/column'
import EncabezadoPagina from '../components/EncabezadoPagina.vue'
import TablaListado from '../components/TablaListado.vue'

function todayUtcIso(): string {
  const now = new Date()
  const y = now.getUTCFullYear()
  const m = String(now.getUTCMonth() + 1).padStart(2, '0')
  const d = String(now.getUTCDate()).padStart(2, '0')
  return `${y}-${m}-${d}`
}

function fechaValida(value: unknown): string | null {
  const raw = Array.isArray(value) ? value[0] : value
  if (typeof raw !== 'string' || !/^\d{4}-\d{2}-\d{2}$/.test(raw)) return null
  return raw
}

const route = useRoute()
const loading = ref(false)
const error = ref<string | null>(null)
const ventas = ref<CajaVentaCobrada[]>([])
const fecha = computed(() => fechaValida(route.query.fecha) ?? todayUtcIso())
const titulo = computed(() => `Ventas cobradas — ${fecha.value}`)
const cajaHref = computed(() => `/caja?fecha=${encodeURIComponent(fecha.value)}`)

function money(n: number) {
  return Number(n).toLocaleString('es-AR', { style: 'currency', currency: 'ARS' })
}

function fechaHora(iso: string) {
  return formatFechaHora(iso)
}

function etiquetaPedido(v: CajaVentaCobrada) {
  if (v.tipo === 'Local') {
    if (v.personas == null) return 'Local · Sin personas'
    return v.personas === 1 ? 'Local · 1 persona' : `Local · ${v.personas} personas`
  }
  return 'Para llevar'
}

async function load() {
  loading.value = true
  error.value = null
  try {
    const { data } = await cajaService.byFecha(fecha.value)
    ventas.value = data.ventas ?? []
  } catch (e: unknown) {
    ventas.value = []
    error.value =
      (e as { response?: { data?: { message?: string } } })?.response?.data?.message ??
      'No se pudieron cargar las ventas cobradas.'
  } finally {
    loading.value = false
  }
}

watch(fecha, load)
onMounted(load)
</script>

<template>
  <div class="menu-page">
    <EncabezadoPagina :titulo="titulo">
      <template #descripcion>
        <p>Pedidos Cobrado del día UTC. Fecha en UTC.</p>
      </template>
      <RouterLink :to="cajaHref" class="back-link">← Caja del día</RouterLink>
    </EncabezadoPagina>

    <Message v-if="error" severity="error" :closable="true" @close="error = null">{{ error }}</Message>

    <TablaListado :value="ventas" :loading="loading" data-key="pedidoId" :rows="10" table-class="menu-table caja-venta-tabla">
      <Column header="Pedido">
        <template #body="{ data }">#{{ data.pedidoId }}</template>
      </Column>
      <Column header="Tipo">
        <template #body="{ data }">{{ etiquetaPedido(data) }}</template>
      </Column>
      <Column header="Fecha cobro">
        <template #body="{ data }">{{ fechaHora(data.fechaCobro) }}</template>
      </Column>
      <Column header="Total">
        <template #body="{ data }">{{ money(data.total) }}</template>
      </Column>
      <Column header="Líneas">
        <template #body="{ data }">
          <ul class="caja-venta-lineas">
            <li v-for="(linea, i) in data.lineas" :key="`${data.pedidoId}-l-${i}`">
              {{ linea.cantidad }} × {{ linea.producto }}
              · {{ money(linea.precioUnitario) }}
              · {{ money(linea.importe) }}
            </li>
          </ul>
        </template>
      </Column>
      <Column header="Pagos">
        <template #body="{ data }">
          <ul class="caja-venta-pagos">
            <li v-for="(pago, i) in data.pagos" :key="`${data.pedidoId}-p-${i}`">
              {{ pago.metodo }} · {{ money(pago.monto) }} · {{ fechaHora(pago.fecha) }}
            </li>
          </ul>
        </template>
      </Column>
      <template #empty>No hay ventas cobradas en esta fecha.</template>
    </TablaListado>
  </div>
</template>
