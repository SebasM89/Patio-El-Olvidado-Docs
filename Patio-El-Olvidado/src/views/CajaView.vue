<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import { useRoute } from 'vue-router'
import { cajaService } from '../services/cajaService'
import type { CajaDiaDetalle, CajaVentaCobrada } from '../types/pago'
import { formatFechaHora } from '../utils/fechaHora'
import Button from 'primevue/button'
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
const exporting = ref(false)
const error = ref<string | null>(null)
const caja = ref<CajaDiaDetalle | null>(null)
const fecha = ref(fechaValida(route.query.fecha) ?? todayUtcIso())

const productos = computed(() => caja.value?.productos ?? [])
const ventas = computed(() => caja.value?.ventas ?? [])
const ventasPreview = computed(() => ventas.value.slice(0, 5))
const ventasTodoHref = computed(() => `/caja/ventas?fecha=${encodeURIComponent(fecha.value)}`)
const sinCobrados = computed(() => productos.value.length === 0 && ventas.value.length === 0)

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
    caja.value = data
  } catch (e: unknown) {
    error.value =
      (e as { response?: { data?: { message?: string } } })?.response?.data?.message ??
      'No se pudo cargar la caja.'
  } finally {
    loading.value = false
  }
}

async function exportPdf() {
  exporting.value = true
  error.value = null
  try {
    await cajaService.exportPdf(fecha.value)
  } catch {
    error.value = 'No se pudo exportar el PDF.'
  } finally {
    exporting.value = false
  }
}

async function exportCsv() {
  exporting.value = true
  error.value = null
  try {
    await cajaService.exportCsv(fecha.value)
  } catch {
    error.value = 'No se pudo exportar el CSV.'
  } finally {
    exporting.value = false
  }
}

onMounted(load)
</script>

<template>
  <div class="menu-page">
    <EncabezadoPagina titulo="Caja del día">
      <template #descripcion>
        <p>Resumen diario, productos vendidos y ventas cobradas. Fecha en UTC.</p>
      </template>
      <RouterLink to="/dashboard" class="back-link">← Menú principal</RouterLink>
      <Button label="Actualizar" icon="pi pi-refresh" :loading="loading" @click="load" />
    </EncabezadoPagina>

    <Message v-if="error" severity="error" :closable="true" @close="error = null">{{ error }}</Message>

    <div class="caja-toolbar">
      <label class="caja-fecha-label">
        Fecha (UTC)
        <input v-model="fecha" type="date" class="caja-fecha-input" @change="load" />
      </label>
      <div class="caja-export-actions">
        <Button
          label="Exportar PDF"
          icon="pi pi-file-pdf"
          severity="secondary"
          :loading="exporting"
          :disabled="loading"
          @click="exportPdf"
        />
        <Button
          label="Exportar CSV"
          icon="pi pi-file"
          severity="secondary"
          :loading="exporting"
          :disabled="loading"
          @click="exportCsv"
        />
      </div>
    </div>

    <section v-if="caja" class="caja-resumen caja-dia">
      <dl class="caja-totales">
        <div>
          <dt>Efectivo</dt>
          <dd>{{ money(caja.totalEfectivo) }}</dd>
        </div>
        <div>
          <dt>Tarjeta</dt>
          <dd>{{ money(caja.totalTarjeta) }}</dd>
        </div>
        <div>
          <dt>Transferencia</dt>
          <dd>{{ money(caja.totalTransferencia) }}</dd>
        </div>
        <div class="caja-total">
          <dt>Total</dt>
          <dd>{{ money(caja.total) }}</dd>
        </div>
      </dl>

      <p v-if="sinCobrados" class="caja-vacio">No hay productos cobrados en esta fecha.</p>

      <template v-else>
        <h2 class="reportes-subtitle caja-seccion-titulo">Productos vendidos</h2>
        <TablaListado :value="productos" :loading="loading" data-key="productoId">
          <Column field="nombre" header="Producto" />
          <Column field="cantidadVendida" header="Cantidad" />
          <Column header="Importe líneas">
            <template #body="{ data }">{{ money(data.importeLineas) }}</template>
          </Column>
          <template #empty>No hay productos cobrados en esta fecha.</template>
        </TablaListado>

        <h2 class="reportes-subtitle caja-seccion-titulo">Ventas cobradas del día</h2>
        <article v-for="v in ventasPreview" :key="v.pedidoId" class="caja-venta">
          <header class="caja-venta-header">
            <strong>Pedido #{{ v.pedidoId }}</strong>
            <span>{{ etiquetaPedido(v) }}</span>
            <span>{{ fechaHora(v.fechaCobro) }}</span>
            <span>{{ money(v.total) }}</span>
          </header>
          <ul class="caja-venta-lineas">
            <li v-for="(linea, i) in v.lineas" :key="`${v.pedidoId}-l-${i}`">
              {{ linea.cantidad }} × {{ linea.producto }}
              · {{ money(linea.precioUnitario) }}
              · {{ money(linea.importe) }}
            </li>
          </ul>
          <ul class="caja-venta-pagos">
            <li v-for="(pago, i) in v.pagos" :key="`${v.pedidoId}-p-${i}`">
              {{ pago.metodo }} · {{ money(pago.monto) }} · {{ fechaHora(pago.fecha) }}
            </li>
          </ul>
        </article>
        <a
          v-if="ventas.length"
          :href="ventasTodoHref"
          target="_blank"
          rel="noopener"
          class="back-link caja-ver-todo"
        >
          Ver todo
        </a>
      </template>
    </section>
  </div>
</template>
