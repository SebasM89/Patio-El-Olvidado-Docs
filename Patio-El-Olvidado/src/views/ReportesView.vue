<script setup lang="ts">
import { computed, onMounted, ref, watch } from 'vue'
import { productoService } from '../services/productoService'
import { reportesService } from '../services/reportesService'
import type { Producto } from '../types/producto'
import type {
  CajaRangoReporte,
  NominaReporte,
  ReporteTab,
  VentasReporte,
} from '../types/reporte'
import Button from 'primevue/button'
import Message from 'primevue/message'
import Select from 'primevue/select'

type ProductoFiltro = 'todos' | number

interface ProductoSelectOption {
  label: string
  value: ProductoFiltro
}

function todayUtcIso(): string {
  const now = new Date()
  const y = now.getUTCFullYear()
  const m = String(now.getUTCMonth() + 1).padStart(2, '0')
  const d = String(now.getUTCDate()).padStart(2, '0')
  return `${y}-${m}-${d}`
}

function firstOfMonthUtcIso(): string {
  const now = new Date()
  const y = now.getUTCFullYear()
  const m = String(now.getUTCMonth() + 1).padStart(2, '0')
  return `${y}-${m}-01`
}

const tab = ref<ReporteTab>('ventas')
const desde = ref(firstOfMonthUtcIso())
const hasta = ref(todayUtcIso())
const dia = ref(desde.value === hasta.value ? desde.value : '')
const loading = ref(false)
const exporting = ref(false)
const error = ref<string | null>(null)
const avisoRango = ref<string | null>(null)

const ventas = ref<VentasReporte | null>(null)
const caja = ref<CajaRangoReporte | null>(null)
const nomina = ref<NominaReporte | null>(null)
const busquedaEmpleado = ref('')
const productoFiltro = ref<ProductoFiltro>('todos')
const catalogoProductos = ref<Producto[]>([])
const catalogoOk = ref(true)
const avisoCatalogo = ref<string | null>(null)

let loadSeq = 0
let catalogoSeq = 0
let syncingDia = false

function money(n: number) {
  return Number(n).toLocaleString('es-AR', { style: 'currency', currency: 'ARS' })
}

function vaciarDatos() {
  ventas.value = null
  caja.value = null
  nomina.value = null
}

function rangoIncompleto() {
  return !desde.value || !hasta.value
}

function rangoInvertido() {
  return Boolean(desde.value && hasta.value && hasta.value < desde.value)
}

function rangoValido() {
  return !rangoIncompleto() && !rangoInvertido()
}

const reporteCargado = computed(() => {
  if (tab.value === 'ventas') return ventas.value !== null
  if (tab.value === 'caja') return caja.value !== null
  return nomina.value !== null
})

const exportDisabled = computed(
  () => loading.value || exporting.value || !rangoValido() || !reporteCargado.value,
)

const busquedaEmpleadoActiva = computed(() => busquedaEmpleado.value.trim().length > 0)
const productoFiltroActivo = computed(() => productoFiltro.value !== 'todos')

const productoSelectOptions = computed<ProductoSelectOption[]>(() => {
  const todos: ProductoSelectOption = { label: 'Todos', value: 'todos' }
  if (!catalogoOk.value) return [todos]

  const ids = new Set<number>()
  const options: ProductoSelectOption[] = [todos]
  for (const p of catalogoProductos.value) {
    ids.add(p.id)
    options.push({
      label: p.activo ? p.nombre : `${p.nombre} (inactivo)`,
      value: p.id,
    })
  }
  for (const r of ventas.value?.productos ?? []) {
    if (!ids.has(r.productoId)) {
      ids.add(r.productoId)
      options.push({ label: r.nombre, value: r.productoId })
    }
  }
  const seleccionado = productoFiltro.value
  if (typeof seleccionado === 'number' && !ids.has(seleccionado)) {
    const ranking = (ventas.value?.productos ?? []).find((p) => p.productoId === seleccionado)
    options.push({
      label: ranking?.nombre ?? `Producto ${seleccionado}`,
      value: seleccionado,
    })
  }
  return options
})

const nominaLineasVisibles = computed(() => {
  const lineas = nomina.value?.lineas ?? []
  const q = busquedaEmpleado.value.trim().toLowerCase()
  if (!q) return lineas
  return lineas.filter((l) => l.empleadoNombre.toLowerCase().includes(q))
})

const nominaHorasVisibles = computed(() =>
  nominaLineasVisibles.value.reduce((acc, l) => acc + l.horas, 0),
)

const nominaMontoVisible = computed(() =>
  nominaLineasVisibles.value.reduce((acc, l) => acc + l.monto, 0),
)

const productosVisibles = computed(() => {
  const productos = ventas.value?.productos ?? []
  if (productoFiltro.value === 'todos') return productos
  return productos.filter((p) => p.productoId === productoFiltro.value)
})

const rankingVacioMensaje = computed(() =>
  productoFiltro.value === 'todos'
    ? 'Sin productos cobrados en el rango.'
    : 'Este producto no tiene ventas cobradas en el rango.',
)

const productosCantidadVisible = computed(() =>
  productosVisibles.value.reduce((acc, p) => acc + p.cantidadVendida, 0),
)

const productosImporteVisible = computed(() =>
  productosVisibles.value.reduce((acc, p) => acc + p.importeLineas, 0),
)

function syncDiaDesdeRango() {
  if (desde.value && hasta.value && desde.value === hasta.value) {
    dia.value = desde.value
  } else {
    dia.value = ''
  }
}

async function loadCatalogo() {
  const seq = ++catalogoSeq
  try {
    const { data } = await productoService.list({ soloActivos: false })
    if (seq !== catalogoSeq) return
    catalogoProductos.value = data
    catalogoOk.value = true
    avisoCatalogo.value = null
  } catch {
    if (seq !== catalogoSeq) return
    catalogoProductos.value = []
    catalogoOk.value = false
    avisoCatalogo.value = 'No se pudo cargar el catálogo de productos.'
    productoFiltro.value = 'todos'
  }
}

async function actualizar() {
  void loadCatalogo()
  await load()
}

async function load() {
  const seq = ++loadSeq
  if (rangoIncompleto()) {
    vaciarDatos()
    avisoRango.value = 'Elegí un rango de fechas para consultar el reporte.'
    error.value = null
    loading.value = false
    return
  }
  if (rangoInvertido()) {
    vaciarDatos()
    avisoRango.value = 'Hasta debe ser mayor o igual a Desde.'
    error.value = null
    loading.value = false
    return
  }

  avisoRango.value = null
  loading.value = true
  error.value = null
  try {
    if (tab.value === 'ventas') {
      const { data } = await reportesService.ventas(desde.value, hasta.value)
      if (seq !== loadSeq) return
      ventas.value = data
    } else if (tab.value === 'caja') {
      const { data } = await reportesService.caja(desde.value, hasta.value)
      if (seq !== loadSeq) return
      caja.value = data
    } else {
      const { data } = await reportesService.nomina(desde.value, hasta.value)
      if (seq !== loadSeq) return
      nomina.value = data
    }
  } catch (e: unknown) {
    if (seq !== loadSeq) return
    vaciarDatos()
    const ax = e as {
      response?: {
        status?: number
        data?: { message?: string; errors?: { propertyName?: string; errorMessage?: string }[] }
      }
    }
    if (ax.response?.status === 400) {
      const first = ax.response.data?.errors?.[0]?.errorMessage
      error.value = first ?? ax.response.data?.message ?? 'Rango de fechas inválido.'
    } else {
      error.value = ax.response?.data?.message ?? 'No se pudo cargar el reporte.'
    }
  } finally {
    if (seq === loadSeq) loading.value = false
  }
}

function limpiarFiltros() {
  loadSeq += 1
  syncingDia = true
  desde.value = ''
  hasta.value = ''
  dia.value = ''
  busquedaEmpleado.value = ''
  productoFiltro.value = 'todos'
  syncingDia = false
  vaciarDatos()
  error.value = null
  avisoRango.value = 'Elegí un rango de fechas para consultar el reporte.'
  loading.value = false
}

async function exportPdf() {
  if (exportDisabled.value) return
  exporting.value = true
  error.value = null
  try {
    if (tab.value === 'ventas') await reportesService.exportVentasPdf(desde.value, hasta.value)
    else if (tab.value === 'caja') await reportesService.exportCajaPdf(desde.value, hasta.value)
    else await reportesService.exportNominaPdf(desde.value, hasta.value)
  } catch {
    error.value = 'No se pudo exportar el PDF.'
  } finally {
    exporting.value = false
  }
}

async function exportCsv() {
  if (exportDisabled.value) return
  exporting.value = true
  error.value = null
  try {
    if (tab.value === 'ventas') await reportesService.exportVentasCsv(desde.value, hasta.value)
    else if (tab.value === 'caja') await reportesService.exportCajaCsv(desde.value, hasta.value)
    else await reportesService.exportNominaCsv(desde.value, hasta.value)
  } catch {
    error.value = 'No se pudo exportar el CSV.'
  } finally {
    exporting.value = false
  }
}

watch(dia, (nuevo) => {
  if (syncingDia) return
  if (!nuevo) return
  syncingDia = true
  desde.value = nuevo
  hasta.value = nuevo
  syncingDia = false
  void load()
})

watch([desde, hasta], () => {
  if (syncingDia) return
  syncingDia = true
  syncDiaDesdeRango()
  syncingDia = false
  void load()
})

watch(tab, () => {
  void load()
})

onMounted(() => {
  void loadCatalogo()
  void load()
})
</script>

<template>
  <div class="menu-page">
    <header class="menu-header">
      <div>
        <h1>Reportes</h1>
        <p>Ventas, caja y nómina. Fechas en UTC.</p>
      </div>
      <div class="header-actions">
        <RouterLink to="/dashboard" class="back-link">← Menú principal</RouterLink>
        <Button label="Actualizar" icon="pi pi-refresh" :loading="loading" @click="actualizar" />
      </div>
    </header>

    <Message v-if="error" severity="error" :closable="true" @close="error = null">{{ error }}</Message>
    <Message v-if="avisoRango" severity="warn" :closable="false">{{ avisoRango }}</Message>

    <div class="reportes-tabs" role="tablist">
      <button
        type="button"
        class="reportes-tab"
        :class="{ active: tab === 'ventas' }"
        @click="tab = 'ventas'"
      >
        Ventas
      </button>
      <button
        type="button"
        class="reportes-tab"
        :class="{ active: tab === 'caja' }"
        @click="tab = 'caja'"
      >
        Caja
      </button>
      <button
        type="button"
        class="reportes-tab"
        :class="{ active: tab === 'nomina' }"
        @click="tab = 'nomina'"
      >
        Nómina
      </button>
    </div>

    <div class="caja-toolbar">
      <label class="caja-fecha-label">
        Día (UTC)
        <input v-model="dia" type="date" class="caja-fecha-input" />
      </label>
      <label class="caja-fecha-label">
        Desde (UTC)
        <input v-model="desde" type="date" class="caja-fecha-input" />
      </label>
      <label class="caja-fecha-label">
        Hasta (UTC)
        <input v-model="hasta" type="date" class="caja-fecha-input" />
      </label>
      <label v-if="tab === 'nomina'" class="caja-fecha-label">
        Buscar empleado
        <input
          v-model="busquedaEmpleado"
          type="text"
          class="caja-fecha-input caja-busqueda-input"
          placeholder="Nombre"
        />
      </label>
      <div v-if="tab === 'ventas'" class="caja-fecha-label">
        <label for="productoFiltro">Producto</label>
        <Select
          id="productoFiltro"
          v-model="productoFiltro"
          :options="productoSelectOptions"
          option-label="label"
          option-value="value"
          filter
          class="caja-producto-select"
        />
      </div>
      <Button
        label="Limpiar filtros"
        icon="pi pi-filter-slash"
        severity="secondary"
        outlined
        @click="limpiarFiltros"
      />
      <div class="caja-export-actions">
        <Button
          label="PDF"
          icon="pi pi-file-pdf"
          severity="secondary"
          :loading="exporting"
          :disabled="exportDisabled"
          @click="exportPdf"
        />
        <Button
          label="CSV"
          icon="pi pi-file"
          severity="secondary"
          :loading="exporting"
          :disabled="exportDisabled"
          @click="exportCsv"
        />
      </div>
    </div>

    <Message
      v-if="tab === 'nomina' && busquedaEmpleadoActiva"
      severity="info"
      :closable="false"
    >
      PDF y CSV exportan el rango completo, no el filtro de empleado.
    </Message>
    <Message
      v-if="tab === 'ventas' && avisoCatalogo"
      severity="warn"
      :closable="false"
    >
      {{ avisoCatalogo }}
    </Message>
    <Message
      v-if="tab === 'ventas' && productoFiltroActivo"
      severity="info"
      :closable="false"
    >
      PDF y CSV exportan el rango completo, no el filtro de producto.
    </Message>

    <section v-if="tab === 'ventas' && ventas" class="caja-resumen">
      <p class="caja-fecha">
        Rango: <strong>{{ ventas.desde }}</strong> → <strong>{{ ventas.hasta }}</strong>
        · Pagos: {{ ventas.cantidadPagos }} · Pedidos: {{ ventas.cantidadPedidos }}
      </p>
      <dl class="caja-totales">
        <div>
          <dt>Efectivo</dt>
          <dd>{{ money(ventas.totalEfectivo) }}</dd>
        </div>
        <div>
          <dt>Tarjeta</dt>
          <dd>{{ money(ventas.totalTarjeta) }}</dd>
        </div>
        <div>
          <dt>Transferencia</dt>
          <dd>{{ money(ventas.totalTransferencia) }}</dd>
        </div>
        <div class="caja-total">
          <dt>Total</dt>
          <dd>{{ money(ventas.total) }}</dd>
        </div>
      </dl>
      <div class="reportes-table-wrap">
        <table class="reportes-table">
          <thead>
            <tr>
              <th>Fecha</th>
              <th>Efectivo</th>
              <th>Tarjeta</th>
              <th>Transferencia</th>
              <th>Total</th>
              <th>Pagos</th>
            </tr>
          </thead>
          <tbody>
            <tr v-for="d in ventas.dias" :key="d.fecha">
              <td>{{ d.fecha }}</td>
              <td>{{ money(d.totalEfectivo) }}</td>
              <td>{{ money(d.totalTarjeta) }}</td>
              <td>{{ money(d.totalTransferencia) }}</td>
              <td>{{ money(d.total) }}</td>
              <td>{{ d.cantidadPagos }}</td>
            </tr>
            <tr v-if="!ventas.dias.length">
              <td colspan="6">Sin pagos completados en el rango.</td>
            </tr>
          </tbody>
        </table>
      </div>

      <h2 class="reportes-subtitle">Ranking por producto</h2>
      <p class="reportes-nota">
        Pedidos Cobrado cuya fecha de cobro (máximo FechaPago Completado) cae en el rango UTC.
        El importe de líneas puede no coincidir con el total cobrado: el descuento RN-05 no se prorratea.
        Cantidad visible: {{ productosCantidadVisible }} · Importe visible: {{ money(productosImporteVisible) }}
      </p>
      <div class="reportes-table-wrap">
        <table class="reportes-table">
          <thead>
            <tr>
              <th>#</th>
              <th>Producto</th>
              <th>Cantidad</th>
              <th>Importe líneas</th>
            </tr>
          </thead>
          <tbody>
            <tr v-for="p in productosVisibles" :key="p.productoId">
              <td>{{ p.ranking }}</td>
              <td>{{ p.nombre }}</td>
              <td>{{ p.cantidadVendida }}</td>
              <td>{{ money(p.importeLineas) }}</td>
            </tr>
            <tr v-if="!productosVisibles.length">
              <td colspan="4">{{ rankingVacioMensaje }}</td>
            </tr>
          </tbody>
        </table>
      </div>
    </section>

    <section v-if="tab === 'caja' && caja" class="caja-resumen">
      <p class="caja-fecha">
        Rango: <strong>{{ caja.desde }}</strong> → <strong>{{ caja.hasta }}</strong>
      </p>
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
      <div class="reportes-table-wrap">
        <table class="reportes-table">
          <thead>
            <tr>
              <th>Fecha</th>
              <th>Efectivo</th>
              <th>Tarjeta</th>
              <th>Transferencia</th>
              <th>Total</th>
            </tr>
          </thead>
          <tbody>
            <tr v-for="d in caja.dias" :key="d.fecha">
              <td>{{ d.fecha }}</td>
              <td>{{ money(d.totalEfectivo) }}</td>
              <td>{{ money(d.totalTarjeta) }}</td>
              <td>{{ money(d.totalTransferencia) }}</td>
              <td>{{ money(d.total) }}</td>
            </tr>
            <tr v-if="!caja.dias.length">
              <td colspan="5">Sin filas de caja en el rango.</td>
            </tr>
          </tbody>
        </table>
      </div>
    </section>

    <section v-if="tab === 'nomina' && nomina" class="caja-resumen">
      <p class="caja-fecha">
        Rango: <strong>{{ nomina.desde }}</strong> → <strong>{{ nomina.hasta }}</strong>
        · Horas: {{ nominaHorasVisibles.toFixed(2) }} · Monto: {{ money(nominaMontoVisible) }}
      </p>
      <div class="reportes-table-wrap">
        <table class="reportes-table">
          <thead>
            <tr>
              <th>Empleado</th>
              <th>Periodo</th>
              <th>Horas</th>
              <th>Tarifa</th>
              <th>Monto</th>
            </tr>
          </thead>
          <tbody>
            <tr v-for="l in nominaLineasVisibles" :key="l.id">
              <td>{{ l.empleadoNombre }}</td>
              <td>{{ l.periodoDesde }} → {{ l.periodoHasta }}</td>
              <td>{{ l.horas.toFixed(2) }}</td>
              <td>{{ money(l.tarifaHoraSnapshot) }}</td>
              <td>{{ money(l.monto) }}</td>
            </tr>
            <tr v-if="!nomina.lineas.length">
              <td colspan="5">Sin liquidaciones que intersecten el rango.</td>
            </tr>
            <tr v-else-if="!nominaLineasVisibles.length">
              <td colspan="5">No hay liquidaciones para ese empleado.</td>
            </tr>
          </tbody>
        </table>
      </div>
    </section>
  </div>
</template>
