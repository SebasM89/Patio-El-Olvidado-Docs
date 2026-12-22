<script setup lang="ts">
import { computed, nextTick, onMounted, onUnmounted, reactive, ref, watch } from 'vue'
import { useRouter } from 'vue-router'
import { useAuthStore } from '../stores/auth'
import { useCarritoStore } from '../stores/carrito'
import { productoService } from '../services/productoService'
import { pedidoService } from '../services/pedidoService'
import { pagoService } from '../services/pagoService'
import type { Producto, ProductoPayload } from '../types/producto'
import type { PedidoTipo } from '../types/pedido'
import type { PagoMetodo } from '../types/pago'
import Button from 'primevue/button'
import InputText from 'primevue/inputtext'
import InputNumber from 'primevue/inputnumber'
import Textarea from 'primevue/textarea'
import Checkbox from 'primevue/checkbox'
import Dialog from 'primevue/dialog'
import Message from 'primevue/message'
import TablaListado from '../components/TablaListado.vue'
import LeyendaAcciones from '../components/LeyendaAcciones.vue'
import Column from 'primevue/column'
import Tag from 'primevue/tag'
import EncabezadoPagina from '../components/EncabezadoPagina.vue'
import Select from 'primevue/select'

interface FiltroOption {
  label: string
  value: string
}

const FILTRO_TODAS = '__todas__'

const auth = useAuthStore()
const carrito = useCarritoStore()
const router = useRouter()
const isAdmin = computed(() => auth.rol === 'Admin')
const isCliente = computed(() => auth.rol === 'Cliente')
const leyendaAcciones = computed(() => {
  if (isAdmin.value) {
    return [
      { icon: 'pi pi-pencil', label: 'Editar' },
      { icon: 'pi pi-trash', label: 'Desactivar' },
    ]
  }
  if (isCliente.value) return [{ icon: 'pi pi-trash', label: 'Quitar' }]
  return []
})

const productos = ref<Producto[]>([])
const catalogoFiltros = ref<Producto[]>([])
const loading = ref(false)
const error = ref<string | null>(null)
const success = ref<string | null>(null)

const filters = reactive({
  q: '',
  categoria: FILTRO_TODAS,
  etiqueta: FILTRO_TODAS,
  soloActivos: true,
})

const dialogVisible = ref(false)
const editingId = ref<number | null>(null)
const form = reactive<ProductoPayload>({
  nombre: '',
  descripcion: '',
  precio: 0,
  categoria: '',
  imagen: '',
  etiquetas: '',
  activo: true,
})

const dialogTitle = computed(() => (editingId.value ? 'Editar producto' : 'Nuevo producto'))

const carritoVisible = ref(false)
const carritoBusy = ref(false)
const metodoPago = ref<PagoMetodo>('Efectivo')
const tipoOptions = [
  { label: 'Local', value: 'Local' as PedidoTipo },
  { label: 'Para llevar', value: 'ParaLlevar' as PedidoTipo },
]
const metodoOptions = [
  { label: 'Efectivo', value: 'Efectivo' as PagoMetodo },
  { label: 'Tarjeta', value: 'Tarjeta' as PagoMetodo },
  { label: 'Transferencia', value: 'Transferencia' as PagoMetodo },
]

function money(n: number) {
  return Number(n).toLocaleString('es-AR', { style: 'currency', currency: 'ARS' })
}

function apiError(e: unknown, fallback: string) {
  return (
    (e as { response?: { data?: { message?: string } } })?.response?.data?.message ?? fallback
  )
}

function pedirProducto(p: Producto) {
  if (!isCliente.value || !p.activo) return
  carrito.agregar(p)
}

function buildPedidoPayload() {
  if (carrito.vacio) {
    error.value = 'Agregá al menos un producto al carrito.'
    return null
  }
  if (carrito.tipo === 'Local') {
    if (carrito.personas < 1 || carrito.personas > 100) {
      error.value = 'Personas debe estar entre 1 y 100.'
      return null
    }
    return {
      tipo: carrito.tipo,
      personas: carrito.personas,
      detalles: carrito.lineas.map((l) => ({ productoId: l.productoId, cantidad: l.cantidad })),
    }
  }
  return {
    tipo: carrito.tipo,
    detalles: carrito.lineas.map((l) => ({ productoId: l.productoId, cantidad: l.cantidad })),
  }
}

async function confirmarCarrito() {
  if (!isCliente.value) return
  const payload = buildPedidoPayload()
  if (!payload) return
  carritoBusy.value = true
  error.value = null
  success.value = null
  try {
    await pedidoService.create(payload)
    carrito.vaciar()
    carritoVisible.value = false
      await router.push({ path: '/pedidos', query: { aviso: 'confirmado' } })
  } catch (e: unknown) {
    error.value = apiError(e, 'No se pudo confirmar el pedido.')
  } finally {
    carritoBusy.value = false
  }
}

async function pagarCarrito() {
  if (!isCliente.value) return
  const payload = buildPedidoPayload()
  if (!payload) return
  carritoBusy.value = true
  error.value = null
  success.value = null
  try {
    const { data: pedido } = await pedidoService.create(payload)
    carrito.vaciar()
    try {
      await pagoService.create({
        pedidoId: pedido.id,
        metodo: metodoPago.value,
        monto: Number(pedido.saldo > 0 ? pedido.saldo : pedido.total),
      })
      carritoVisible.value = false
      await router.push({ path: '/pedidos', query: { aviso: 'cobrado' } })
    } catch (e: unknown) {
      carritoVisible.value = false
      await router.push({
        path: '/pedidos',
        query: {
          aviso: 'cobro-fallido',
          detalle: apiError(e, 'El pedido quedó en preparación. Podés reintentar el pago.'),
        },
      })
    }
  } catch (e: unknown) {
    error.value = apiError(e, 'No se pudo crear el pedido.')
  } finally {
    carritoBusy.value = false
  }
}

const categoriaOptions = computed<FiltroOption[]>(() => {
  const values = uniqueSorted(
    catalogoFiltros.value.map((p) => p.categoria.trim()).filter(Boolean),
  )
  return [{ label: 'Todas', value: FILTRO_TODAS }, ...values.map((value) => ({ label: value, value }))]
})

const etiquetaOptions = computed<FiltroOption[]>(() => {
  const values = uniqueSorted(catalogoFiltros.value.flatMap((p) => etiquetaList(p.etiquetas)))
  return [{ label: 'Todas', value: FILTRO_TODAS }, ...values.map((value) => ({ label: value, value }))]
})

let loadSeq = 0
let catalogoSeq = 0
let searchTimer: ReturnType<typeof setTimeout> | null = null
let skipFilterWatch = false

function uniqueSorted(values: string[]): string[] {
  return [...new Set(values)].sort((a, b) => a.localeCompare(b, 'es', { sensitivity: 'base' }))
}

function soloActivosConsulta() {
  return isAdmin.value ? filters.soloActivos : true
}

function filtroConsulta(value: string) {
  return value && value !== FILTRO_TODAS ? value : undefined
}

async function loadCatalogoFiltros() {
  const seq = ++catalogoSeq
  try {
    const { data } = await productoService.list({
      soloActivos: soloActivosConsulta(),
    })
    if (seq !== catalogoSeq) return
    catalogoFiltros.value = data
    if (
      filters.categoria !== FILTRO_TODAS &&
      !data.some((p) => p.categoria.trim() === filters.categoria)
    ) {
      filters.categoria = FILTRO_TODAS
    }
    if (
      filters.etiqueta !== FILTRO_TODAS &&
      !data.some((p) => etiquetaList(p.etiquetas).includes(filters.etiqueta))
    ) {
      filters.etiqueta = FILTRO_TODAS
    }
  } catch {
    if (seq !== catalogoSeq) return
  }
}

async function load() {
  const seq = ++loadSeq
  loading.value = true
  error.value = null
  try {
    const { data } = await productoService.list({
      q: filters.q || undefined,
      categoria: filtroConsulta(filters.categoria),
      etiqueta: filtroConsulta(filters.etiqueta),
      soloActivos: soloActivosConsulta(),
    })
    if (seq !== loadSeq) return
    productos.value = data
  } catch (e: unknown) {
    if (seq !== loadSeq) return
    error.value =
      (e as { response?: { data?: { message?: string } } })?.response?.data?.message ??
      'No se pudo cargar el menú.'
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

async function limpiarFiltro() {
  skipFilterWatch = true
  if (searchTimer) {
    clearTimeout(searchTimer)
    searchTimer = null
  }
  filters.q = ''
  filters.categoria = FILTRO_TODAS
  filters.etiqueta = FILTRO_TODAS
  if (isAdmin.value) filters.soloActivos = true
  await nextTick()
  skipFilterWatch = false
  await Promise.all([loadCatalogoFiltros(), load()])
}

function openCreate() {
  editingId.value = null
  Object.assign(form, {
    nombre: '',
    descripcion: '',
    precio: 0,
    categoria: '',
    imagen: '',
    etiquetas: '',
    activo: true,
  })
  dialogVisible.value = true
}

function openEdit(p: Producto) {
  editingId.value = p.id
  Object.assign(form, {
    nombre: p.nombre,
    descripcion: p.descripcion ?? '',
    precio: p.precio,
    categoria: p.categoria,
    imagen: p.imagen ?? '',
    etiquetas: p.etiquetas ?? '',
    activo: p.activo,
  })
  dialogVisible.value = true
}

async function save() {
  if (!isAdmin.value) return
  error.value = null
  success.value = null
  const payload: ProductoPayload = {
    nombre: form.nombre.trim(),
    descripcion: form.descripcion?.toString().trim() || null,
    precio: Number(form.precio),
    categoria: form.categoria.trim(),
    imagen: form.imagen?.toString().trim() || null,
    etiquetas: form.etiquetas?.toString().trim() || null,
    activo: form.activo,
  }
  try {
    if (editingId.value) {
      await productoService.update(editingId.value, payload)
      success.value = 'Producto actualizado.'
    } else {
      await productoService.create(payload)
      success.value = 'Producto creado.'
    }
    dialogVisible.value = false
    await Promise.all([loadCatalogoFiltros(), load()])
  } catch (e: unknown) {
    const status = (e as { response?: { status?: number; data?: { message?: string } } })?.response
      ?.status
    if (status === 403) {
      error.value = 'Solo el administrador puede modificar el menú.'
    } else {
      error.value =
        (e as { response?: { data?: { message?: string } } })?.response?.data?.message ??
        'No se pudo guardar el producto.'
    }
  }
}

async function remove(p: Producto) {
  if (!isAdmin.value) return
  if (!confirm(`¿Desactivar "${p.nombre}"? (soft-delete)`)) return
  error.value = null
  try {
    await productoService.remove(p.id)
    success.value = 'Producto desactivado.'
    await Promise.all([loadCatalogoFiltros(), load()])
  } catch (e: unknown) {
    const status = (e as { response?: { status?: number } })?.response?.status
    error.value =
      status === 403
        ? 'Solo el administrador puede modificar el menú.'
        : 'No se pudo eliminar el producto.'
  }
}

function etiquetaList(raw: string | null): string[] {
  if (!raw) return []
  return raw.split(',').map((t) => t.trim()).filter(Boolean)
}

watch(
  () => filters.q,
  () => {
    if (skipFilterWatch) return
    scheduleSearch()
  },
)

watch(
  () => [filters.categoria, filters.etiqueta] as const,
  () => {
    if (skipFilterWatch) return
    void load()
  },
)

watch(
  () => filters.soloActivos,
  () => {
    if (skipFilterWatch || !isAdmin.value) return
    void Promise.all([loadCatalogoFiltros(), load()])
  },
)

onMounted(() => {
  void Promise.all([loadCatalogoFiltros(), load()])
})

onUnmounted(() => {
  if (searchTimer) clearTimeout(searchTimer)
})
</script>

<template>
  <div class="menu-page">
    <EncabezadoPagina titulo="Menú">
      <template #descripcion>
        <p>Catálogo de productos</p>
      </template>
      <RouterLink to="/dashboard" class="back-link">← Menú principal</RouterLink>
      <button
        v-if="isCliente"
        type="button"
        class="carrito-btn"
        aria-label="Abrir carrito"
        @click="carritoVisible = true"
      >
        <i class="pi pi-shopping-cart" />
        <span v-if="carrito.cantidadItems" class="carrito-badge">{{ carrito.cantidadItems }}</span>
      </button>
      <Button
        v-if="isAdmin"
        class="btn-nuevo-producto"
        label="Nuevo producto"
        icon="pi pi-plus"
        @click="openCreate"
      />
    </EncabezadoPagina>

    <Message v-if="error" severity="error" :closable="true" @close="error = null">{{ error }}</Message>
    <Message v-if="success" severity="success" :closable="true" @close="success = null">{{
      success
    }}</Message>

    <section class="filters">
      <div class="filter-field">
        <label for="q">Buscar</label>
        <InputText id="q" v-model="filters.q" placeholder="Nombre o descripción" class="w-full" />
      </div>
      <div class="filter-field">
        <label for="categoria">Categoría</label>
        <Select
          id="categoria"
          v-model="filters.categoria"
          :options="categoriaOptions"
          option-label="label"
          option-value="value"
          placeholder="Todas"
          filter
          class="w-full"
        />
      </div>
      <div class="filter-field">
        <label for="etiqueta">Etiqueta</label>
        <Select
          id="etiqueta"
          v-model="filters.etiqueta"
          :options="etiquetaOptions"
          option-label="label"
          option-value="value"
          placeholder="Todas"
          filter
          class="w-full"
        />
      </div>
      <div v-if="isAdmin" class="filter-field check">
        <label for="soloActivos">Solo activos</label>
        <Checkbox id="soloActivos" v-model="filters.soloActivos" binary />
      </div>
      <div class="filter-actions">
        <Button label="Limpiar filtro" icon="pi pi-filter-slash" severity="secondary" @click="limpiarFiltro" />
      </div>
      <LeyendaAcciones :items="leyendaAcciones" />
    </section>

    <TablaListado :value="productos" :loading="loading" data-key="id" :rows="20">
      <Column header="Producto">
        <template #body="{ data }">
          <div class="product-cell">
            <img
              v-if="data.imagen"
              :src="data.imagen"
              :alt="data.nombre"
              class="thumb"
              loading="lazy"
            />
            <div>
              <strong>{{ data.nombre }}</strong>
              <p class="desc">{{ data.descripcion || '—' }}</p>
            </div>
          </div>
        </template>
      </Column>
      <Column field="categoria" header="Categoría" />
      <Column header="Precio">
        <template #body="{ data }">
          {{ Number(data.precio).toLocaleString('es-AR', { style: 'currency', currency: 'ARS' }) }}
        </template>
      </Column>
      <Column v-if="!isCliente" header="Etiquetas">
        <template #body="{ data }">
          <div class="tags">
            <Tag v-for="t in etiquetaList(data.etiquetas)" :key="t" :value="t" severity="secondary" />
          </div>
        </template>
      </Column>
      <Column v-if="isAdmin" header="Estado">
        <template #body="{ data }">
          <Tag :value="data.activo ? 'Activo' : 'Inactivo'" :severity="data.activo ? 'success' : 'danger'" />
        </template>
      </Column>
      <Column v-if="isCliente" header="Pedir" style="width: 11.5rem">
        <template #body="{ data }">
          <div v-if="carrito.cantidadDe(data.id) > 0" class="pedir-contador">
            <InputNumber
              :model-value="carrito.cantidadDe(data.id)"
              :min="1"
              show-buttons
              class="qty"
              @update:model-value="(v: number | null) => carrito.setCantidad(data.id, v)"
            />
            <Button
              icon="pi pi-trash"
              text
              rounded
              severity="danger"
              aria-label="Quitar"
              @click="carrito.quitar(data.id)"
            />
          </div>
          <Button
            v-else
            label="Pedir"
            icon="pi pi-plus"
            size="small"
            :disabled="!data.activo"
            @click="pedirProducto(data)"
          />
        </template>
      </Column>
      <Column v-if="isAdmin" header="Acciones" style="width: 10rem">
        <template #body="{ data }">
          <div class="row-actions">
            <Button icon="pi pi-pencil" text rounded aria-label="Editar" @click="openEdit(data)" />
            <Button
              icon="pi pi-trash"
              text
              rounded
              severity="danger"
              aria-label="Desactivar"
              :disabled="!data.activo"
              @click="remove(data)"
            />
          </div>
        </template>
      </Column>
      <template #empty>No hay productos para mostrar.</template>
    </TablaListado>

    <Dialog
      v-model:visible="dialogVisible"
      :header="dialogTitle"
      modal
      :style="{ width: 'min(520px, 95vw)' }"
    >
      <form class="product-form" @submit.prevent="save">
        <label for="nombre">Nombre</label>
        <InputText id="nombre" v-model="form.nombre" class="w-full" required />

        <label for="descripcion">Descripción</label>
        <Textarea id="descripcion" v-model="form.descripcion" rows="3" class="w-full" />

        <label for="precio">Precio</label>
        <InputNumber id="precio" v-model="form.precio" mode="currency" currency="ARS" locale="es-AR" class="w-full" />

        <label for="cat">Categoría</label>
        <InputText id="cat" v-model="form.categoria" class="w-full" required />

        <label for="imagen">Imagen (URL)</label>
        <InputText id="imagen" v-model="form.imagen" class="w-full" placeholder="https://..." />

        <label for="etiquetas">Etiquetas (separadas por coma)</label>
        <InputText id="etiquetas" v-model="form.etiquetas" class="w-full" placeholder="vegano,sin gluten" />

        <div class="check-row">
          <Checkbox id="activo" v-model="form.activo" binary />
          <label for="activo">Activo</label>
        </div>

        <div class="form-actions product-form-actions">
          <Button type="button" label="Cancelar" severity="secondary" text class="btn-cancelar" @click="dialogVisible = false" />
          <Button type="submit" label="Guardar" />
        </div>
      </form>
    </Dialog>

    <Dialog
      v-if="isCliente"
      v-model:visible="carritoVisible"
      header="Carrito"
      modal
      :style="{ width: 'min(520px, 95vw)' }"
    >
      <div class="carrito-panel">
        <p v-if="carrito.vacio" class="hint">El carrito está vacío.</p>
        <ul v-else class="carrito-lineas">
          <li v-for="linea in carrito.lineas" :key="linea.productoId">
            <div>
              <strong>{{ linea.nombre }}</strong>
              <p class="desc">{{ money(linea.precio) }} · {{ linea.cantidad }} ×</p>
            </div>
            <div class="pedir-contador">
              <InputNumber
                :model-value="linea.cantidad"
                :min="1"
                show-buttons
                class="qty"
                @update:model-value="(v: number | null) => carrito.setCantidad(linea.productoId, v)"
              />
              <Button
                icon="pi pi-trash"
                text
                rounded
                severity="danger"
                aria-label="Quitar"
                @click="carrito.quitar(linea.productoId)"
              />
            </div>
          </li>
        </ul>

        <label for="tipoCarrito">Tipo</label>
        <Select
          id="tipoCarrito"
          :model-value="carrito.tipo"
          :options="tipoOptions"
          option-label="label"
          option-value="value"
          class="w-full"
          @update:model-value="(v: PedidoTipo) => carrito.setTipo(v)"
        />

        <template v-if="carrito.tipo === 'Local'">
          <label for="personasCarrito">Personas</label>
          <InputNumber
            id="personasCarrito"
            :model-value="carrito.personas"
            :min="1"
            :max="100"
            show-buttons
            class="w-full"
            @update:model-value="(v: number | null) => carrito.setPersonas(v)"
          />
        </template>

        <p class="subtotal-preview"><strong>Subtotal estimado:</strong> {{ money(carrito.subtotal) }}</p>

        <label for="metodoCarrito">Método de pago</label>
        <Select
          id="metodoCarrito"
          v-model="metodoPago"
          :options="metodoOptions"
          option-label="label"
          option-value="value"
          class="w-full"
        />

        <div class="form-actions">
          <Button
            type="button"
            label="Confirmar"
            severity="secondary"
            :disabled="carrito.vacio || carritoBusy"
            :loading="carritoBusy"
            @click="confirmarCarrito"
          />
          <Button
            type="button"
            label="Pagar"
            :disabled="carrito.vacio || carritoBusy"
            :loading="carritoBusy"
            @click="pagarCarrito"
          />
        </div>
      </div>
    </Dialog>
  </div>
</template>
