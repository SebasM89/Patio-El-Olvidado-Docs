<script setup lang="ts">
import { computed, nextTick, onMounted, onUnmounted, reactive, ref, watch } from 'vue'
import { useAuthStore } from '../stores/auth'
import { inventarioService } from '../services/inventarioService'
import { proveedorService } from '../services/proveedorService'
import type { Proveedor } from '../types/proveedor'
import { formatFechaHora } from '../utils/fechaHora'
import type {
  CreateStockItemPayload,
  MovimientoStock,
  ProveedorInventario,
  RegistrarMovimientoPayload,
  StockItem,
  TipoMovimientoStock,
  UnidadStock,
  UpdateStockItemPayload,
} from '../types/inventario'
import Button from 'primevue/button'
import InputText from 'primevue/inputtext'
import InputNumber from 'primevue/inputnumber'
import Textarea from 'primevue/textarea'
import Checkbox from 'primevue/checkbox'
import Select from 'primevue/select'
import Dialog from 'primevue/dialog'
import Message from 'primevue/message'
import TablaListado from '../components/TablaListado.vue'
import LeyendaAcciones from '../components/LeyendaAcciones.vue'
import Column from 'primevue/column'
import Tag from 'primevue/tag'
import EncabezadoPagina from '../components/EncabezadoPagina.vue'

const auth = useAuthStore()
const isAdmin = computed(() => auth.rol === 'Admin')
const leyendaAcciones = computed(() => {
  const items = [{ icon: 'pi pi-list', label: 'Movimientos' }]
  if (!isAdmin.value) return items
  return [
    ...items,
    { icon: 'pi pi-pencil', label: 'Editar' },
    { icon: 'pi pi-arrow-right-arrow-left', label: 'Registrar movimiento' },
    { icon: 'pi pi-trash', label: 'Desactivar' },
    { icon: 'pi pi-check', label: 'Activar' },
  ]
})

const items = ref<StockItem[]>([])
const loading = ref(false)
const error = ref<string | null>(null)
const success = ref<string | null>(null)

const filters = reactive({
  q: '',
  activo: 'todos' as 'todos' | 'activos' | 'inactivos',
  unidad: 'todas' as 'todas' | UnidadStock,
  proveedorId: 'todos' as 'todos' | number,
})

const activoOptions = [
  { label: 'Todos', value: 'todos' },
  { label: 'Activos', value: 'activos' },
  { label: 'Inactivos', value: 'inactivos' },
]
const unidadOptions: UnidadStock[] = [
  'Unidad',
  'Kg',
  'g',
  'L',
  'ml',
  'Botella',
  'Lata',
  'Caja',
  'Docena',
  'Barril',
]
const unidadFilterOptions = [
  { label: 'Todas', value: 'todas' },
  ...unidadOptions.map((unidad) => ({ label: unidad, value: unidad })),
]
const proveedoresFiltro = ref<ProveedorInventario[]>([])
const proveedorFilterOptions = computed(() => [
  { label: 'Todos', value: 'todos' as const },
  ...proveedoresFiltro.value.map((proveedor) => ({
    label: proveedor.activo ? proveedor.nombre : `${proveedor.nombre} (inactivo)`,
    value: proveedor.id,
  })),
])
const tipoOptions: TipoMovimientoStock[] = ['Entrada', 'Salida']

const dialogVisible = ref(false)
const formError = ref<string | null>(null)
const editingId = ref<number | null>(null)
const editingCantidadActual = ref(0)
const form = reactive({
  nombre: '',
  descripcion: '',
  unidad: 'Unidad' as UnidadStock,
  stockMinimo: null as number | null,
  cantidadInicial: null as number | null,
  precioCompra: null as number | null,
  activo: true,
  proveedorId: null as number | null,
})

const movVisible = ref(false)
const movError = ref<string | null>(null)
const movItem = ref<StockItem | null>(null)
const movForm = reactive({
  tipo: 'Entrada' as TipoMovimientoStock,
  cantidad: null as number | null,
  precioCompra: null as number | null,
  motivo: '',
  proveedorId: null as number | null,
})
const proveedoresActivos = ref<Proveedor[]>([])
const catalogoProveedores = ref<Proveedor[]>([])

const historialVisible = ref(false)
const historialItem = ref<StockItem | null>(null)
const historial = ref<MovimientoStock[]>([])
const historialLoading = ref(false)

const confirmVisible = ref(false)
const pendingEstado = ref<{ item: StockItem; activo: boolean } | null>(null)

const dialogTitle = computed(() => (editingId.value ? 'Editar ítem' : 'Nuevo ítem'))
const confirmTitle = computed(() =>
  pendingEstado.value?.activo ? 'Activar ítem' : 'Desactivar ítem',
)
const confirmMessage = computed(() => {
  if (!pendingEstado.value) return ''
  const nombre = pendingEstado.value.item.nombre
  return pendingEstado.value.activo
    ? `¿Estás seguro de activar "${nombre}"?`
    : `¿Estás seguro de desactivar "${nombre}"?`
})
const confirmActionLabel = computed(() => (pendingEstado.value?.activo ? 'Activar' : 'Desactivar'))

const opcionesProveedorForm = computed(() => {
  const activos = catalogoProveedores.value.filter((p) => p.activo)
  const otro = activos.filter((p) => p.nombre === 'Otro')
  const resto = activos.filter((p) => p.nombre !== 'Otro')
  const actual = catalogoProveedores.value.find((p) => p.id === form.proveedorId)
  if (actual && !actual.activo) {
    return [{ ...actual, nombre: `${actual.nombre} (inactivo)` }, ...otro, ...resto]
  }
  return [...otro, ...resto]
})

function proveedorHabitualLabel(item: StockItem) {
  if (!item.proveedorNombre) return '—'
  return item.proveedorActivo === false ? `${item.proveedorNombre} (inactivo)` : item.proveedorNombre
}

function proveedorLabel(item: StockItem) {
  if (item.proveedorNombre) return proveedorHabitualLabel(item)
  if (item.ultimoProveedorEntradaNombre) {
    const nombre =
      item.ultimoProveedorEntradaActivo === false
        ? `${item.ultimoProveedorEntradaNombre} (inactivo)`
        : item.ultimoProveedorEntradaNombre
    return `${nombre} (última entrada)`
  }
  return '—'
}

function habitualActivoId(item: StockItem) {
  if (item.proveedorId && item.proveedorActivo) return item.proveedorId
  return null
}

function qty(n: number) {
  return Number(n).toLocaleString('es-AR', { maximumFractionDigits: 3 })
}

function money(n?: number | null) {
  if (n == null) return '—'
  return Number(n).toLocaleString('es-AR', { style: 'currency', currency: 'ARS' })
}

function precioHint(unidad: string) {
  return `Precio por 1 ${unidad}. No es el total de la compra.`
}

function apiMessage(e: unknown, fallback: string) {
  return (e as { response?: { data?: { message?: string } } })?.response?.data?.message ?? fallback
}

let loadSeq = 0
let searchTimer: ReturnType<typeof setTimeout> | null = null
let skipFilterWatch = false

async function load() {
  const seq = ++loadSeq
  loading.value = true
  error.value = null
  try {
    const { data } = await inventarioService.list({
      q: filters.q.trim() || undefined,
      activo: filters.activo === 'todos' ? undefined : filters.activo === 'activos',
      unidad: filters.unidad === 'todas' ? undefined : filters.unidad,
      proveedorId: filters.proveedorId === 'todos' ? undefined : filters.proveedorId,
    })
    if (seq !== loadSeq) return
    items.value = data
  } catch (e: unknown) {
    if (seq !== loadSeq) return
    error.value = apiMessage(e, 'No se pudo cargar el inventario.')
  } finally {
    if (seq === loadSeq) loading.value = false
  }
}

function scheduleSearch() {
  if (searchTimer) clearTimeout(searchTimer)
  searchTimer = setTimeout(() => {
    void load()
  }, 300)
}

async function loadCatalogoProveedores() {
  if (!isAdmin.value) {
    catalogoProveedores.value = []
    return
  }
  try {
    const { data } = await proveedorService.list()
    catalogoProveedores.value = data
  } catch {
    catalogoProveedores.value = []
  }
}

async function openCreate() {
  formError.value = null
  editingId.value = null
  Object.assign(form, {
    nombre: '',
    descripcion: '',
    unidad: 'Unidad',
    stockMinimo: null,
    cantidadInicial: null,
    precioCompra: null,
    activo: true,
    proveedorId: null,
  })
  await loadCatalogoProveedores()
  dialogVisible.value = true
}

async function openEdit(item: StockItem) {
  formError.value = null
  editingId.value = item.id
  editingCantidadActual.value = item.cantidadActual
  Object.assign(form, {
    nombre: item.nombre,
    descripcion: item.descripcion ?? '',
    unidad: item.unidad,
    stockMinimo: item.stockMinimo,
    cantidadInicial: 0,
    precioCompra: item.precioCompra ?? null,
    activo: item.activo,
    proveedorId: item.proveedorId ?? null,
  })
  await loadCatalogoProveedores()
  dialogVisible.value = true
}

async function save() {
  if (!isAdmin.value) return
  formError.value = null
  success.value = null
  if (!form.nombre.trim()) {
    formError.value = 'El nombre es obligatorio.'
    return
  }
  if (!editingId.value && (form.cantidadInicial == null || Number(form.cantidadInicial) <= 0)) {
    formError.value = 'La cantidad inicial es obligatoria y debe ser mayor a cero.'
    return
  }
  if (!editingId.value && (form.precioCompra == null || Number(form.precioCompra) <= 0)) {
    formError.value = 'El precio de compra es obligatorio y debe ser mayor a cero.'
    return
  }
  if (form.stockMinimo == null || Number(form.stockMinimo) <= 0) {
    formError.value = 'El stock mínimo es obligatorio y debe ser mayor a cero.'
    return
  }
  if (!editingId.value && Number(form.stockMinimo) > Number(form.cantidadInicial)) {
    formError.value = 'El stock mínimo no puede ser mayor que la cantidad inicial.'
    return
  }
  if (editingId.value && editingCantidadActual.value > 0 && Number(form.stockMinimo) > editingCantidadActual.value) {
    formError.value = 'El stock mínimo no puede ser mayor que la cantidad actual.'
    return
  }
  if (!editingId.value && !form.proveedorId) {
    formError.value = 'El proveedor es obligatorio.'
    return
  }
  try {
    if (editingId.value) {
      const payload: UpdateStockItemPayload = {
        nombre: form.nombre.trim(),
        descripcion: form.descripcion.trim() || null,
        stockMinimo: Number(form.stockMinimo),
        activo: form.activo,
        proveedorId: form.proveedorId,
      }
      await inventarioService.update(editingId.value, payload)
      success.value = 'Ítem actualizado.'
    } else {
      const payload: CreateStockItemPayload = {
        nombre: form.nombre.trim(),
        descripcion: form.descripcion.trim() || null,
        unidad: form.unidad,
        stockMinimo: Number(form.stockMinimo),
        cantidadInicial: Number(form.cantidadInicial),
        activo: form.activo,
        proveedorId: form.proveedorId,
        precioCompra: Number(form.precioCompra),
      }
      await inventarioService.create(payload)
      success.value = 'Ítem creado.'
    }
    dialogVisible.value = false
    await load()
  } catch (e: unknown) {
    formError.value = apiMessage(e, 'No se pudo guardar el ítem.')
  }
}

function pedirCambioEstado(item: StockItem, activo: boolean) {
  if (!isAdmin.value) return
  if (item.activo === activo) return
  pendingEstado.value = { item, activo }
  confirmVisible.value = true
}

function cancelarCambioEstado() {
  confirmVisible.value = false
  pendingEstado.value = null
}

async function confirmarCambioEstado() {
  if (!isAdmin.value || !pendingEstado.value) return
  const { item, activo } = pendingEstado.value
  confirmVisible.value = false
  pendingEstado.value = null
  error.value = null
  success.value = null
  try {
    await inventarioService.update(item.id, {
      nombre: item.nombre,
      descripcion: item.descripcion ?? null,
      stockMinimo: item.stockMinimo,
      activo,
      proveedorId: item.proveedorId ?? null,
    })
    success.value = activo ? `"${item.nombre}" quedó activo.` : `"${item.nombre}" quedó inactivo.`
    await load()
  } catch (e: unknown) {
    error.value = apiMessage(e, activo ? 'No se pudo activar el ítem.' : 'No se pudo desactivar el ítem.')
  }
}

async function openMovimiento(item: StockItem) {
  movError.value = null
  if (!isAdmin.value) return
  movItem.value = item
  Object.assign(movForm, {
    tipo: 'Entrada',
    cantidad: null,
    precioCompra: null,
    motivo: '',
    proveedorId: habitualActivoId(item),
  })
  movVisible.value = true
  try {
    const { data } = await proveedorService.list({ activo: true })
    proveedoresActivos.value = data
  } catch {
    proveedoresActivos.value = []
  }
}

watch(
  () => movForm.tipo,
  (tipo) => {
    if (tipo === 'Salida') {
      movForm.proveedorId = null
      movForm.precioCompra = null
      return
    }
    if (movItem.value) movForm.proveedorId = habitualActivoId(movItem.value)
  },
)

async function registrarMovimiento() {
  if (!isAdmin.value || !movItem.value) return
  movError.value = null
  success.value = null
  if (movForm.cantidad == null || Number(movForm.cantidad) <= 0) {
    movError.value =
      movForm.tipo === 'Entrada'
        ? 'La cantidad adquirida es obligatoria y debe ser mayor a cero.'
        : 'La cantidad es obligatoria y debe ser mayor a cero.'
    return
  }
  if (movForm.tipo === 'Entrada' && (movForm.precioCompra == null || Number(movForm.precioCompra) <= 0)) {
    movError.value = 'El precio de compra es obligatorio y debe ser mayor a cero.'
    return
  }
  const payload: RegistrarMovimientoPayload = {
    tipo: movForm.tipo,
    cantidad: Number(movForm.cantidad),
    motivo: movForm.motivo.trim() || null,
    proveedorId: movForm.tipo === 'Entrada' ? movForm.proveedorId : null,
    precioCompra: movForm.tipo === 'Entrada' ? Number(movForm.precioCompra) : null,
  }
  try {
    await inventarioService.registrarMovimiento(movItem.value.id, payload)
    success.value = 'Movimiento registrado.'
    movVisible.value = false
    await load()
  } catch (e: unknown) {
    movError.value = apiMessage(e, 'No se pudo registrar el movimiento.')
  }
}

async function openHistorial(item: StockItem) {
  historialItem.value = item
  historialVisible.value = true
  historialLoading.value = true
  historial.value = []
  try {
    const { data } = await inventarioService.movimientos(item.id)
    historial.value = data
  } catch (e: unknown) {
    error.value = apiMessage(e, 'No se pudo cargar el historial.')
    historialVisible.value = false
  } finally {
    historialLoading.value = false
  }
}

async function limpiarFiltros() {
  skipFilterWatch = true
  if (searchTimer) {
    clearTimeout(searchTimer)
    searchTimer = null
  }
  filters.q = ''
  filters.activo = 'todos'
  filters.unidad = 'todas'
  filters.proveedorId = 'todos'
  await nextTick()
  skipFilterWatch = false
  await load()
}

watch(
  () => filters.q,
  () => {
    if (skipFilterWatch) return
    scheduleSearch()
  },
)

watch(
  () => [filters.activo, filters.unidad, filters.proveedorId] as const,
  () => {
    if (skipFilterWatch) return
    void load()
  },
)

async function loadProveedoresFiltro() {
  try {
    const { data } = await inventarioService.proveedoresFiltro()
    proveedoresFiltro.value = data
  } catch {
    proveedoresFiltro.value = []
  }
}

onMounted(() => {
  void load()
  void loadProveedoresFiltro()
})

onUnmounted(() => {
  if (searchTimer) clearTimeout(searchTimer)
})
</script>

<template>
  <div class="menu-page">
    <EncabezadoPagina titulo="Inventario">
      <template #descripcion>
        <p>Stock, movimientos, proveedor habitual y alertas</p>
      </template>
      <RouterLink to="/dashboard" class="back-link">← Menú principal</RouterLink>
      <Button v-if="isAdmin" label="Nuevo ítem" icon="pi pi-plus" @click="openCreate" />
    </EncabezadoPagina>

    <Message v-if="error" severity="error" :closable="true" @close="error = null">{{ error }}</Message>
    <Message v-if="success" severity="success" :closable="true" @close="success = null">{{
      success
    }}</Message>

    <section class="filters">
      <div class="filter-field">
        <label for="q">Buscar</label>
        <InputText
          id="q"
          v-model="filters.q"
          placeholder="Nombre, descripción o proveedor"
          class="w-full"
        />
      </div>
      <div class="filter-field">
        <label for="activo">Estado</label>
        <Select
          id="activo"
          v-model="filters.activo"
          :options="activoOptions"
          option-label="label"
          option-value="value"
          class="w-full"
        />
      </div>
      <div class="filter-field">
        <label for="unidadFiltro">Unidad</label>
        <Select
          id="unidadFiltro"
          v-model="filters.unidad"
          :options="unidadFilterOptions"
          option-label="label"
          option-value="value"
          class="w-full"
        />
      </div>
      <div class="filter-field">
        <label for="proveedorFiltro">Proveedor</label>
        <Select
          id="proveedorFiltro"
          v-model="filters.proveedorId"
          :options="proveedorFilterOptions"
          option-label="label"
          option-value="value"
          class="w-full"
        />
      </div>
      <div class="filter-actions">
        <Button
          label="Limpiar filtros"
          icon="pi pi-filter-slash"
          severity="secondary"
          outlined
          :disabled="loading"
          @click="limpiarFiltros"
        />
      </div>
      <LeyendaAcciones :items="leyendaAcciones" />
    </section>

    <TablaListado :value="items" :loading="loading" data-key="id">
      <Column field="nombre" header="Nombre" />
      <Column header="Proveedor">
        <template #body="{ data }">{{ proveedorLabel(data) }}</template>
      </Column>
      <Column header="Cantidad actual">
        <template #body="{ data }">{{ qty(data.cantidadActual) }}</template>
      </Column>
      <Column header="Precio de compra">
        <template #body="{ data }">{{ money(data.precioCompra) }}</template>
      </Column>
      <Column header="Stock mínimo">
        <template #body="{ data }">{{ qty(data.stockMinimo) }}</template>
      </Column>
      <Column header="Estado">
        <template #body="{ data }">
          <Tag :value="data.activo ? 'Activo' : 'Inactivo'" :severity="data.activo ? 'success' : 'danger'" />
        </template>
      </Column>
      <Column header="Acciones" style="width: 14rem">
        <template #body="{ data }">
          <div class="row-actions">
            <Button
              icon="pi pi-list"
              text
              rounded
              aria-label="Movimientos"
              @click="openHistorial(data)"
            />
            <Button
              v-if="isAdmin"
              icon="pi pi-pencil"
              text
              rounded
              aria-label="Editar"
              @click="openEdit(data)"
            />
            <Button
              v-if="isAdmin"
              icon="pi pi-arrow-right-arrow-left"
              text
              rounded
              aria-label="Registrar movimiento"
              :disabled="!data.activo"
              @click="openMovimiento(data)"
            />
            <Button
              v-if="isAdmin && data.activo"
              icon="pi pi-trash"
              text
              rounded
              severity="danger"
              aria-label="Desactivar"
              @click="pedirCambioEstado(data, false)"
            />
            <Button
              v-else-if="isAdmin"
              icon="pi pi-check"
              text
              rounded
              severity="success"
              aria-label="Activar"
              @click="pedirCambioEstado(data, true)"
            />
          </div>
        </template>
      </Column>
      <template #empty>No hay ítems para mostrar.</template>
    </TablaListado>

    <Dialog
      v-model:visible="dialogVisible"
      :header="dialogTitle"
      modal
      class="inventario-item-dialog"
      :style="{ width: 'min(480px, 95vw)' }"
    >
      <form class="product-form" @submit.prevent="save">
        <Message v-if="formError" severity="error" :closable="true" @close="formError = null">
          {{ formError }}
        </Message>
        <label for="nombre">Nombre</label>
        <InputText id="nombre" v-model="form.nombre" class="w-full" required />

        <label for="descripcion">Descripción</label>
        <Textarea id="descripcion" v-model="form.descripcion" rows="2" class="w-full" auto-resize />

        <template v-if="!editingId">
          <label for="unidad">Unidad</label>
          <Select
            id="unidad"
            v-model="form.unidad"
            :options="unidadOptions"
            class="w-full"
          />

          <label for="cantidadInicial">Cantidad inicial</label>
          <InputNumber
            id="cantidadInicial"
            v-model="form.cantidadInicial"
            :min="0.001"
            :max-fraction-digits="3"
            :min-fraction-digits="0"
            class="w-full"
          />
          <p class="hint">Obligatoria y mayor a cero. Queda como cantidad actual. Después la cantidad actual solo cambia con un movimiento.</p>

          <label for="precioCompra">Precio de compra</label>
          <InputNumber
            id="precioCompra"
            v-model="form.precioCompra"
            mode="currency"
            currency="ARS"
            locale="es-AR"
            :min="0.01"
            :max-fraction-digits="2"
            class="w-full"
          />
          <p class="hint">{{ precioHint(form.unidad) }}</p>
        </template>
        <template v-else>
          <label for="precioCompraLectura">Precio de compra</label>
          <InputText id="precioCompraLectura" :model-value="money(form.precioCompra)" class="w-full" readonly />
          <p class="hint">La unidad, la cantidad actual y el precio de compra no se editan. La cantidad actual cambia con un movimiento. El precio de compra se actualiza con cada entrada.</p>
        </template>

        <label for="proveedorHabitual">{{ editingId ? 'Proveedor habitual (opcional)' : 'Proveedor' }}</label>
        <Select
          id="proveedorHabitual"
          v-model="form.proveedorId"
          :options="opcionesProveedorForm"
          option-label="nombre"
          option-value="id"
          :placeholder="editingId ? 'Sin proveedor' : 'Elegí un proveedor'"
          :show-clear="!!editingId"
          class="w-full"
        />
        <p v-if="!editingId" class="hint">Obligatorio. Usá Otro para un minorista o una compra ocasional.</p>

        <label for="stockMinimo">Stock mínimo</label>
        <InputNumber
          id="stockMinimo"
          v-model="form.stockMinimo"
          :min="0.001"
          :max-fraction-digits="3"
          :min-fraction-digits="0"
          class="w-full"
        />
        <p class="hint">
          {{ editingId ? 'Obligatorio, mayor a cero y, si hay stock, no mayor que la cantidad actual.' : 'Obligatorio, mayor a cero y no mayor que la cantidad inicial.' }} Si el ítem está activo y la cantidad actual queda en este valor o por debajo, entra en alerta.
        </p>

        <div class="check-row">
          <Checkbox id="activo" v-model="form.activo" binary />
          <label for="activo">Activo</label>
        </div>

        <div class="form-actions product-form-actions">
          <Button type="button" label="Cancelar" severity="secondary" class="inventario-cancelar btn-cancelar" @click="dialogVisible = false" />
          <Button type="submit" label="Guardar" />
        </div>
      </form>
    </Dialog>

    <Dialog
      v-model:visible="movVisible"
      :header="movItem ? `Movimiento — ${movItem.nombre}` : 'Movimiento'"
      modal
      :style="{ width: 'min(420px, 95vw)' }"
    >
      <form class="product-form" @submit.prevent="registrarMovimiento">
        <Message v-if="movError" severity="error" :closable="true" @close="movError = null">
          {{ movError }}
        </Message>
        <p v-if="movItem">Cantidad actual: {{ qty(movItem.cantidadActual) }} {{ movItem.unidad }}</p>
        <p class="hint">{{ movForm.tipo === 'Entrada' ? 'Cantidad adquirida es lo que entra en este movimiento.' : 'Cantidad es lo que sale en este movimiento.' }}</p>
        <label for="tipo">Tipo</label>
        <Select id="tipo" v-model="movForm.tipo" :options="tipoOptions" class="w-full" />

        <label for="cantidad">{{ movForm.tipo === 'Entrada' ? 'Cantidad adquirida' : 'Cantidad' }}</label>
        <InputNumber
          id="cantidad"
          v-model="movForm.cantidad"
          :min="0.001"
          :max-fraction-digits="3"
          :min-fraction-digits="0"
          class="w-full"
        />

        <template v-if="movForm.tipo === 'Entrada'">
          <label for="precioCompraMov">Precio de compra</label>
          <InputNumber
            id="precioCompraMov"
            v-model="movForm.precioCompra"
            mode="currency"
            currency="ARS"
            locale="es-AR"
            :min="0.01"
            :max-fraction-digits="2"
            class="w-full"
          />
          <p v-if="movItem" class="hint">{{ precioHint(movItem.unidad) }}</p>

          <label for="proveedor">Proveedor (opcional)</label>
          <Select
            id="proveedor"
            v-model="movForm.proveedorId"
            :options="proveedoresActivos"
            option-label="nombre"
            option-value="id"
            placeholder="Sin proveedor"
            show-clear
            class="w-full"
          />
        </template>

        <label for="motivo">Motivo</label>
        <InputText id="motivo" v-model="movForm.motivo" class="w-full" />

        <div class="form-actions">
          <Button type="button" label="Cancelar" severity="secondary" class="inventario-cancelar btn-cancelar" @click="movVisible = false" />
          <Button type="submit" label="Registrar" :disabled="movForm.cantidad == null" />
        </div>
      </form>
    </Dialog>

    <Dialog
      v-model:visible="historialVisible"
      :header="historialItem ? `Movimientos — ${historialItem.nombre}` : 'Movimientos'"
      modal
      :style="{ width: 'min(780px, 95vw)' }"
    >
      <p v-if="historialItem" class="hint">Proveedor habitual: {{ proveedorHabitualLabel(historialItem) }}</p>
      <TablaListado :value="historial" :loading="historialLoading" data-key="id" table-class="">
        <Column header="Fecha">
          <template #body="{ data }">{{ formatFechaHora(data.fechaUtc) }}</template>
        </Column>
        <Column field="tipo" header="Tipo" />
        <Column header="Cantidad adquirida">
          <template #body="{ data }">{{ qty(data.cantidad) }}</template>
        </Column>
        <Column header="Precio de compra">
          <template #body="{ data }">{{ money(data.precioCompra) }}</template>
        </Column>
        <Column header="Motivo">
          <template #body="{ data }">{{ data.motivo || '—' }}</template>
        </Column>
        <Column header="Proveedor">
          <template #body="{ data }">{{ data.proveedorNombre || '—' }}</template>
        </Column>
        <Column header="Registró">
          <template #body="{ data }">{{ data.registradoPorNombre || '—' }}</template>
        </Column>
        <template #empty>Sin movimientos.</template>
      </TablaListado>
    </Dialog>

    <Dialog
      v-model:visible="confirmVisible"
      :header="confirmTitle"
      modal
      :closable="true"
      :style="{ width: 'min(420px, 95vw)' }"
      @hide="cancelarCambioEstado"
    >
      <p class="confirm-copy">{{ confirmMessage }}</p>
      <div class="form-actions">
        <Button type="button" label="Cancelar" severity="secondary" class="inventario-cancelar btn-cancelar" @click="cancelarCambioEstado" />
        <Button
          type="button"
          :label="confirmActionLabel"
          :severity="pendingEstado?.activo ? 'success' : 'danger'"
          @click="confirmarCambioEstado"
        />
      </div>
    </Dialog>
  </div>
</template>

<style scoped>
:deep(.inventario-item-dialog .form-actions.product-form-actions) {
  display: grid;
  grid-template-columns: 1fr 1fr;
  justify-content: stretch;
  justify-items: stretch;
  gap: 0.65rem;
}

:deep(.inventario-item-dialog .form-actions.product-form-actions .p-button) {
  width: 100%;
  min-height: 2.5rem;
  justify-content: center;
}
</style>
