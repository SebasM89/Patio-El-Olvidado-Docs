<script setup lang="ts">
import { computed, nextTick, onMounted, onUnmounted, reactive, ref, watch } from 'vue'
import { useRouter } from 'vue-router'
import { useAuthStore } from '../stores/auth'
import { useCarritoStore } from '../stores/carrito'
import { pedidoService } from '../services/pedidoService'
import { promocionService } from '../services/promocionService'
import { productoService } from '../services/productoService'
import { escucharCatalogoCambio } from '../utils/catalogoSync'
import type { CreatePromocionPayload, Promocion, UpdatePromocionPayload } from '../types/promocion'
import type { Producto } from '../types/producto'
import Button from 'primevue/button'
import InputText from 'primevue/inputtext'
import Textarea from 'primevue/textarea'
import Checkbox from 'primevue/checkbox'
import Select from 'primevue/select'
import MultiSelect from 'primevue/multiselect'
import Dialog from 'primevue/dialog'
import InputNumber from 'primevue/inputnumber'
import Message from 'primevue/message'
import type { PedidoTipo } from '../types/pedido'
import { apiMessage, listApiValidationMessages } from '../utils/apiValidation'
import {
  subtotalProductosPromo,
  totalPedidoApartadoPromo,
  DESCUENTO_PEDIDO_APARTADO,
} from '../utils/promocionPedido'
import TablaListado from '../components/TablaListado.vue'
import LeyendaAcciones from '../components/LeyendaAcciones.vue'
import Column from 'primevue/column'
import Tag from 'primevue/tag'
import EncabezadoPagina from '../components/EncabezadoPagina.vue'

const auth = useAuthStore()
const carrito = useCarritoStore()
const router = useRouter()
const isAdmin = computed(() => auth.rol === 'Admin')
const isCliente = computed(() => auth.rol === 'Cliente')
const tipoPedidoOptions = [
  { label: 'Local', value: 'Local' as PedidoTipo },
  { label: 'Para llevar', value: 'ParaLlevar' as PedidoTipo },
]
const promoCarritoAvisoVisible = ref(false)
const promoPendiente = ref<Promocion | null>(null)
const promoCheckoutVisible = ref(false)
const promoCheckoutBusy = ref(false)
const promoCheckoutErrors = ref<string[]>([])
const promoCheckout = reactive({
  tipo: 'Local' as PedidoTipo,
  personas: 2,
})
const pestana = ref<'activas' | 'todas'>('activas')
const esTodas = computed(() => isAdmin.value && pestana.value === 'todas')
const leyendaAcciones = [
  { icon: 'pi pi-pencil', label: 'Editar' },
  { icon: 'pi pi-trash', label: 'Dar de baja' },
]

const items = ref<Promocion[]>([])
const loading = ref(false)
const error = ref<string | null>(null)
const success = ref<string | null>(null)
const POLL_MS = 3000
let loadSeq = 0
let searchTimer: ReturnType<typeof setTimeout> | null = null
let skipFilterWatch = false
let pollTimer: ReturnType<typeof setInterval> | null = null
let focusTimer: ReturnType<typeof setTimeout> | null = null
let dejarDeEscucharCatalogo: (() => void) | null = null

const propias = computed(() => items.value.filter((item) => item.alcance !== 'General'))
const itemsCliente = computed(() => [
  ...propias.value,
  ...items.value.filter((item) => item.alcance === 'General'),
])

const filters = reactive({
  q: '',
  activo: 'todos' as 'todos' | 'activos' | 'inactivos',
  vigente: 'todos' as 'todos' | 'vigentes' | 'no-vigentes',
})

const activoOptions = [
  { label: 'Todos', value: 'todos' },
  { label: 'Activos', value: 'activos' },
  { label: 'Inactivos', value: 'inactivos' },
]

const vigenteOptions = [
  { label: 'Todas', value: 'todos' },
  { label: 'Vigentes hoy', value: 'vigentes' },
  { label: 'Fuera de vigencia', value: 'no-vigentes' },
]

const tipoOptions = [
  { label: 'Comida', value: 'Comida' },
  { label: 'Bebida', value: 'Bebida' },
  { label: 'Picada', value: 'Picada' },
  { label: 'Comida y bebida', value: 'Comida y bebida' },
]

const dialogVisible = ref(false)
const dialogError = ref<string | null>(null)
const editingId = ref<number | null>(null)
const confirmVisible = ref(false)
const pendingBaja = ref<Promocion | null>(null)
const confirmTitle = 'Dar de baja promoción'
const confirmMessage = computed(() => {
  if (!pendingBaja.value) return ''
  return `"${pendingBaja.value.nombre}" deja de estar activa y ya no se ofrece a los clientes. La fila no se borra: queda en el catálogo como inactiva.`
})
const comidas = ref<Producto[]>([])
const comidasLoading = ref(false)
const alcanceOptions = [
  { label: 'Según compras del cliente', value: 'Cliente' },
  { label: 'General, para todos', value: 'General' },
]

const form = reactive({
  nombre: '',
  descripcion: '',
  tipo: 'Comida',
  alcance: 'Cliente' as 'Cliente' | 'General',
  productoIds: [] as number[],
  comprasCada: 5,
  vigenteDesde: '',
  vigenteHasta: '',
  activo: true,
})

const dialogTitle = computed(() => (editingId.value ? 'Editar promoción' : 'Nueva promoción'))

function hoyUtc() {
  const d = new Date()
  const y = d.getUTCFullYear()
  const m = String(d.getUTCMonth() + 1).padStart(2, '0')
  const day = String(d.getUTCDate()).padStart(2, '0')
  return `${y}-${m}-${day}`
}

function formatFecha(iso: string) {
  const [y, m, d] = iso.slice(0, 10).split('-')
  if (!y || !m || !d) return iso
  return `${d}/${m}/${y}`
}

function nombresComida(item: Promocion) {
  return (item.productos ?? []).map((p) => p.nombre).filter(Boolean).join(', ')
}

function esPorCompras(item: Promocion) {
  return item.alcance !== 'General'
}

function pedidosComprados(item: Promocion) {
  return item.comprasAlActivar ?? item.comprasCompletadas ?? 0
}

function tipoEnFrase(tipo: string) {
  if (tipo === 'Comida y bebida') return 'comida y bebida'
  return tipo.trim().toLowerCase()
}

function beneficioCliente(item: Promocion) {
  const comidas = nombresComida(item)
  const tipo = tipoEnFrase(item.tipo || '')
  if (comidas) return `Recibís ${comidas}.`
  if (tipo) return `Es una cortesía de ${tipo} que el local anota en tu pedido.`
  return 'Es una cortesía que el local anota en tu pedido.'
}

function activacionCliente(item: Promocion) {
  if (!esPorCompras(item)) return ''
  if (item.comprasCada > 1) return `Se activa cada ${item.comprasCada} pedidos comprados.`
  return 'Se activa con tus pedidos comprados.'
}

function promoReclamadaId() {
  return carrito.promocionReclamada?.id ?? null
}

function estaReclamada(item: Promocion) {
  return promoReclamadaId() === item.id
}

function yaReclamadaConfirmada(item: Promocion) {
  return item.yaReclamada === true || item.YaReclamada === true
}

function formatMoney(n: number) {
  return n.toLocaleString('es-AR', { style: 'currency', currency: 'ARS' })
}

const promoCheckoutDetalle = computed(() => {
  const id = carrito.promocionReclamada?.id
  if (!id) return null
  return itemsCliente.value.find((item) => item.id === id) ?? null
})

const promoCheckoutSubtotal = computed(() =>
  subtotalProductosPromo(promoCheckoutDetalle.value?.productos),
)

const promoCheckoutTotal = computed(() => totalPedidoApartadoPromo(promoCheckoutSubtotal.value))

const promoCheckoutDescuentoPct = computed(() => Math.round(DESCUENTO_PEDIDO_APARTADO * 100))

function abrirCheckoutPromo(item: Promocion) {
  if (yaReclamadaConfirmada(item)) return
  carrito.reclamarPromocion({ id: item.id, nombre: item.nombre })
  promoCheckout.tipo = carrito.tipo
  promoCheckout.personas = carrito.personas
  promoCheckoutErrors.value = []
  promoCheckoutVisible.value = true
}

function reclamarPromocion(item: Promocion) {
  if (!isCliente.value) return
  if (yaReclamadaConfirmada(item)) return
  if (!carrito.vacio) {
    promoPendiente.value = item
    promoCarritoAvisoVisible.value = true
    return
  }
  abrirCheckoutPromo(item)
}

function confirmarReclamoConCarrito() {
  const item = promoPendiente.value
  promoCarritoAvisoVisible.value = false
  promoPendiente.value = null
  if (!item) return
  abrirCheckoutPromo(item)
}

function cancelarReclamoConCarrito() {
  promoCarritoAvisoVisible.value = false
  promoPendiente.value = null
}

function buildPromoPedidoPayload() {
  const promo = carrito.promocionReclamada
  if (!promo) {
    promoCheckoutErrors.value = ['No hay promoción reclamada.']
    return null
  }
  if (promoCheckout.tipo === 'Local') {
    if (promoCheckout.personas < 1 || promoCheckout.personas > 100) {
      promoCheckoutErrors.value = ['Personas debe estar entre 1 y 100.']
      return null
    }
    return {
      tipo: promoCheckout.tipo,
      personas: promoCheckout.personas,
      promocionId: promo.id,
      detalles: [] as { productoId: number; cantidad: number }[],
    }
  }
  return {
    tipo: promoCheckout.tipo,
    promocionId: promo.id,
    detalles: [] as { productoId: number; cantidad: number }[],
  }
}

async function confirmarPedidoPromo() {
  if (!isCliente.value) return
  const payload = buildPromoPedidoPayload()
  if (!payload) return
  promoCheckoutBusy.value = true
  promoCheckoutErrors.value = []
  try {
    await pedidoService.create(payload)
    carrito.quitarPromocionReclamada()
    promoCheckoutVisible.value = false
    await load(true)
    await router.push({ path: '/pedidos', query: { aviso: 'confirmado' } })
  } catch (e: unknown) {
    promoCheckoutErrors.value = listApiValidationMessages(
      e,
      'No se pudo confirmar el pedido de promoción.',
    )
    if (promoCheckoutErrors.value.some((msg) => msg.includes('Ya reclamaste'))) {
      carrito.quitarPromocionReclamada()
      promoCheckoutVisible.value = false
      await load(true)
    }
  } finally {
    promoCheckoutBusy.value = false
  }
}

function quitarReclamo(item: Promocion) {
  if (promoReclamadaId() !== item.id) return
  carrito.quitarPromocionReclamada()
  success.value = 'Se quitó la promoción reclamada.'
}

async function loadComidas() {
  if (!isAdmin.value) return
  comidasLoading.value = true
  try {
    const { data } = await productoService.list({ soloActivos: true })
    comidas.value = data
  } catch (e: unknown) {
    error.value = apiMessage(e, 'No se pudo cargar la comida del menú.')
  } finally {
    comidasLoading.value = false
  }
}

async function load(silent = false) {
  const seq = ++loadSeq
  if (!silent) {
    loading.value = true
    error.value = null
  }
  try {
    const { data } = await promocionService.list(
      isAdmin.value
        ? {
            q: filters.q.trim() || undefined,
            activo: esTodas.value
              ? filters.activo === 'todos'
                ? undefined
                : filters.activo === 'activos'
              : true,
            vigente: filters.vigente === 'todos' ? undefined : filters.vigente === 'vigentes',
          }
        : {},
    )
    if (seq !== loadSeq) return
    items.value = data
    const pendienteId = carrito.promocionReclamada?.id
    if (
      isCliente.value &&
      pendienteId != null &&
      data.some((item) => item.id === pendienteId && item.yaReclamada)
    ) {
      carrito.quitarPromocionReclamada()
      promoCheckoutVisible.value = false
    }
  } catch (e: unknown) {
    if (seq !== loadSeq) return
    if (!silent) error.value = apiMessage(e, 'No se pudieron cargar las promociones.')
  } finally {
    if (seq === loadSeq && !silent) loading.value = false
  }
}

function refrescarEnVivo() {
  void load(true)
  if (isAdmin.value) void loadComidas()
}

function refrescarSiVisible() {
  if (document.visibilityState !== 'visible') return
  refrescarEnVivo()
}

function programarRefrescoPorFoco() {
  if (focusTimer) clearTimeout(focusTimer)
  focusTimer = setTimeout(() => {
    focusTimer = null
    refrescarSiVisible()
  }, 150)
}

function scheduleSearch() {
  if (searchTimer) clearTimeout(searchTimer)
  searchTimer = setTimeout(() => {
    void load()
  }, 300)
}

async function limpiarFiltros() {
  skipFilterWatch = true
  if (searchTimer) {
    clearTimeout(searchTimer)
    searchTimer = null
  }
  filters.q = ''
  filters.activo = 'todos'
  filters.vigente = 'todos'
  await nextTick()
  skipFilterWatch = false
  await load()
}

function comidasAsignadas() {
  return Array.isArray(form.productoIds) ? form.productoIds.filter((id) => Number(id) > 0) : []
}

async function mostrarErrorDialogo(mensaje: string) {
  dialogError.value = mensaje
  await nextTick()
  const contenido = document.querySelector('.promo-dialog .p-dialog-content')
  if (contenido instanceof HTMLElement) contenido.scrollTo({ top: 0 })
  document.querySelector('.promo-dialog .p-message')?.scrollIntoView({ block: 'nearest' })
}

function openCreate() {
  editingId.value = null
  dialogError.value = null
  const hoy = hoyUtc()
  Object.assign(form, {
    nombre: '',
    descripcion: '',
    tipo: 'Comida',
    alcance: 'Cliente',
    productoIds: [],
    comprasCada: 5,
    vigenteDesde: hoy,
    vigenteHasta: hoy,
    activo: true,
  })
  dialogVisible.value = true
}

function openEdit(item: Promocion) {
  editingId.value = item.id
  dialogError.value = null
  Object.assign(form, {
    nombre: item.nombre,
    descripcion: item.descripcion,
    tipo: item.tipo,
    alcance: item.alcance === 'General' ? 'General' : 'Cliente',
    productoIds: (item.productos ?? []).map((p) => p.productoId),
    comprasCada: item.comprasCada,
    vigenteDesde: item.vigenteDesde.slice(0, 10),
    vigenteHasta: item.vigenteHasta.slice(0, 10),
    activo: item.activo,
  })
  dialogVisible.value = true
}

function payloadBase(): CreatePromocionPayload {
  return {
    nombre: form.nombre.trim(),
    descripcion: form.descripcion.trim(),
    tipo: form.tipo,
    alcance: form.alcance,
    productoIds: [...comidasAsignadas()],
    comprasCada: form.alcance === 'General' ? Math.max(1, Number(form.comprasCada) || 1) : Number(form.comprasCada),
    vigenteDesde: form.vigenteDesde,
    vigenteHasta: form.vigenteHasta,
  }
}

async function save() {
  if (!isAdmin.value) return
  error.value = null
  dialogError.value = null
  success.value = null
  const compras = Number(form.comprasCada)
  if (comidasAsignadas().length === 0) {
    await mostrarErrorDialogo('Asigná al menos una comida del menú. No se puede guardar la promoción sin comida.')
    return
  }
  const idsActivos = new Set(comidas.value.map((c) => c.id))
  if (comidas.value.length > 0 && comidasAsignadas().some((id) => !idsActivos.has(id))) {
    await mostrarErrorDialogo('Solo podés incluir comida activa del menú.')
    return
  }
  if (!form.nombre.trim() || !form.descripcion.trim() || !form.tipo || !form.vigenteDesde || !form.vigenteHasta) {
    await mostrarErrorDialogo('Completá nombre, descripción, tipo y vigencia.')
    return
  }
  if (form.alcance === 'Cliente' && (!Number.isInteger(compras) || compras < 1)) {
    await mostrarErrorDialogo('Las compras para activar deben ser un entero mayor o igual a 1.')
    return
  }
  if (form.vigenteHasta < form.vigenteDesde) {
    await mostrarErrorDialogo('La vigencia hasta no puede ser anterior a la vigencia desde.')
    return
  }
  try {
    if (editingId.value) {
      const payload: UpdatePromocionPayload = { ...payloadBase(), activo: form.activo }
      await promocionService.update(editingId.value, payload)
      success.value = 'Promoción actualizada.'
    } else {
      await promocionService.create(payloadBase())
      success.value = 'Promoción creada.'
    }
    dialogVisible.value = false
    await load()
  } catch (e: unknown) {
    await mostrarErrorDialogo(apiMessage(e, 'No se pudo guardar la promoción.'))
  }
}

function pedirBaja(item: Promocion) {
  if (!isAdmin.value || !item.activo) return
  pendingBaja.value = item
  confirmVisible.value = true
}

function cancelarBaja() {
  confirmVisible.value = false
  pendingBaja.value = null
}

async function confirmarBaja() {
  if (!isAdmin.value || !pendingBaja.value) return
  const item = pendingBaja.value
  confirmVisible.value = false
  pendingBaja.value = null
  error.value = null
  success.value = null
  try {
    await promocionService.remove(item.id)
    success.value = `"${item.nombre}" quedó inactiva.`
    await load()
  } catch (e: unknown) {
    error.value = apiMessage(e, 'No se pudo dar de baja la promoción.')
  }
}

function abrirPestana(destino: 'activas' | 'todas') {
  if (pestana.value === destino) return
  pestana.value = destino
}

watch(
  () => filters.q,
  () => {
    if (skipFilterWatch || !isAdmin.value) return
    scheduleSearch()
  },
)

watch(
  () => [filters.activo, filters.vigente] as const,
  () => {
    if (skipFilterWatch || !isAdmin.value) return
    void load()
  },
)

watch(pestana, async () => {
  if (!isAdmin.value) return
  skipFilterWatch = true
  filters.activo = 'todos'
  await nextTick()
  skipFilterWatch = false
  await load()
})

onMounted(async () => {
  await Promise.all([load(), loadComidas()])
  document.addEventListener('visibilitychange', refrescarSiVisible)
  window.addEventListener('focus', programarRefrescoPorFoco)
  dejarDeEscucharCatalogo = escucharCatalogoCambio(() => {
    refrescarEnVivo()
  })
  pollTimer = setInterval(() => {
    refrescarSiVisible()
  }, POLL_MS)
})

onUnmounted(() => {
  if (searchTimer) clearTimeout(searchTimer)
  if (pollTimer) clearInterval(pollTimer)
  if (focusTimer) clearTimeout(focusTimer)
  document.removeEventListener('visibilitychange', refrescarSiVisible)
  window.removeEventListener('focus', programarRefrescoPorFoco)
  dejarDeEscucharCatalogo?.()
})
</script>

<template>
  <div class="menu-page">
    <EncabezadoPagina titulo="Promociones">
      <template #descripcion>
        <p v-if="isAdmin && esTodas">
          Promociones activas e inactivas. Cada promoción se activa para el cliente al cumplir múltiplos de compras cobradas. El pedido aparte del cliente aplica descuento RN-13.
        </p>
        <p v-else-if="isAdmin">
          Cada promoción se activa para el cliente al cumplir múltiplos de compras cobradas. El pedido aparte aplica descuento sobre productos incluidos.
          En esta pestaña se listan solo las activas.
        </p>
        <p v-else>
          Promociones de la casa y las que se activan por tus pedidos comprados, en el salón o para llevar.
          Reclamá una para confirmar un pedido aparte con descuento sobre los productos incluidos; no mezcla con el carrito de menú.
        </p>
      </template>
      <RouterLink to="/dashboard" class="back-link">← Menú principal</RouterLink>
      <Button v-if="isAdmin" label="Nueva promoción" icon="pi pi-plus" @click="openCreate" />
    </EncabezadoPagina>

    <Message v-if="error" severity="error" :closable="true" @close="error = null">{{ error }}</Message>
    <Message v-if="success" severity="success" :closable="true" @close="success = null">{{
      success
    }}</Message>

    <div v-if="isAdmin" class="promo-tabs" role="tablist" aria-label="Listado de promociones">
      <button
        type="button"
        class="promo-tab"
        role="tab"
        :aria-selected="pestana === 'activas'"
        :class="{ active: pestana === 'activas' }"
        @click="abrirPestana('activas')"
      >
        Activas
      </button>
      <button
        type="button"
        class="promo-tab"
        role="tab"
        :aria-selected="pestana === 'todas'"
        :class="{ active: pestana === 'todas' }"
        @click="abrirPestana('todas')"
      >
        Todas
      </button>
    </div>

    <section v-if="isAdmin" class="filters">
      <div class="filter-field">
        <label for="q">Buscar</label>
        <InputText id="q" v-model="filters.q" placeholder="Nombre o descripción" class="w-full" />
      </div>
      <div v-if="esTodas" class="filter-field">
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
        <label for="vigente">Vigencia</label>
        <Select
          id="vigente"
          v-model="filters.vigente"
          :options="vigenteOptions"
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

    <TablaListado
      v-if="isAdmin"
      :value="items"
      :loading="loading"
      data-key="id"
      :rows="esTodas ? 15 : 20"
      :siempre-paginar="esTodas"
    >
      <Column field="nombre" header="Nombre" />
      <Column field="tipo" header="Tipo" />
      <Column header="Incluye">
        <template #body="{ data }">{{ nombresComida(data) || 'Sin comida' }}</template>
      </Column>
      <Column header="Alcance">
        <template #body="{ data }">
          {{ data.alcance === 'General' ? 'General' : `Cada ${data.comprasCada}` }}
        </template>
      </Column>
      <Column field="descripcion" header="Descripción" />
      <Column header="Desde">
        <template #body="{ data }">{{ formatFecha(data.vigenteDesde) }}</template>
      </Column>
      <Column header="Hasta">
        <template #body="{ data }">{{ formatFecha(data.vigenteHasta) }}</template>
      </Column>
      <Column header="Estado">
        <template #body="{ data }">
          <Tag :value="data.activo ? 'Activo' : 'Inactivo'" :severity="data.activo ? 'success' : 'danger'" />
        </template>
      </Column>
      <Column header="Acciones" style="width: 8rem">
        <template #body="{ data }">
          <div class="row-actions">
            <Button icon="pi pi-pencil" text rounded aria-label="Editar" @click="openEdit(data)" />
            <Button
              icon="pi pi-trash"
              text
              rounded
              severity="danger"
              aria-label="Dar de baja"
              :disabled="!data.activo"
              @click="pedirBaja(data)"
            />
          </div>
        </template>
      </Column>
      <template #empty>
        {{ esTodas ? 'No hay promociones para mostrar.' : 'No hay promociones activas para mostrar.' }}
      </template>
    </TablaListado>

    <section v-else class="promo-cliente">
      <p v-if="loading" class="promo-estado">Cargando promociones…</p>
      <p v-else-if="items.length === 0" class="promo-estado">
        No tenés promociones activas. Se activan cuando tus pedidos comprados, en el salón o para llevar,
        llegan justo a un múltiplo (por ejemplo 5, 10 o 15 si la promoción es cada 5). Un pedido en
        preparación, listo, entregado o cancelado no cuenta. En un pedido aparte aplican descuento sobre los productos incluidos.
      </p>
      <ul v-else class="promo-list">
        <li
          v-for="item in itemsCliente"
          :key="item.id"
          class="promo-card"
          :class="esPorCompras(item) ? 'promo-card-compras' : 'promo-card-general'"
        >
          <header class="promo-card-head">
            <h2 class="promo-card-title">{{ item.nombre }}</h2>
            <div class="promo-card-tags">
              <span v-if="item.tipo" class="promo-tag">{{ item.tipo }}</span>
              <span
                class="promo-tag"
                :class="esPorCompras(item) ? 'promo-tag-compras' : 'promo-tag-general'"
              >
                {{ esPorCompras(item) ? 'Tu promo' : 'De la casa' }}
              </span>
            </div>
          </header>
          <div class="promo-card-body">
            <div class="promo-beneficio">
              <p class="promo-beneficio-titulo">Qué recibís</p>
              <p class="promo-beneficio-texto">{{ beneficioCliente(item) }}</p>
            </div>
            <div v-if="esPorCompras(item)" class="promo-card-compras-box">
              <p class="promo-card-activacion">{{ activacionCliente(item) }}</p>
              <div class="promo-resumen-compras">
                <span class="promo-compras-numero">{{ pedidosComprados(item) }}</span>
                <span class="promo-compras-etiqueta">pedidos comprados</span>
              </div>
            </div>
          </div>
          <footer class="promo-card-meta">
            <span>Vigente del {{ formatFecha(item.vigenteDesde) }} al {{ formatFecha(item.vigenteHasta) }}</span>
          </footer>
          <div v-if="isCliente" class="promo-card-actions">
            <Button
              v-if="yaReclamadaConfirmada(item)"
              type="button"
              label="Ya reclamada"
              icon="pi pi-check"
              severity="secondary"
              disabled
              class="promo-btn-ya-reclamada"
            />
            <template v-else-if="estaReclamada(item)">
              <Button
                type="button"
                label="Confirmar pedido de promoción"
                icon="pi pi-check"
                class="promo-btn-reclamar"
                @click="abrirCheckoutPromo(item)"
              />
              <Button
                type="button"
                label="Quitar reclamo"
                severity="secondary"
                outlined
                class="promo-btn-reclamada"
                @click="quitarReclamo(item)"
              />
            </template>
            <Button
              v-else
              type="button"
              label="Reclamar promoción"
              icon="pi pi-gift"
              class="promo-btn-reclamar"
              @click="reclamarPromocion(item)"
            />
          </div>
        </li>
      </ul>
    </section>

    <Dialog
      v-model:visible="dialogVisible"
      :header="dialogTitle"
      modal
      class="promo-dialog"
      :style="{ width: 'min(520px, 95vw)' }"
    >
      <form class="product-form" @submit.prevent="save">
        <Message v-if="dialogError" severity="error" :closable="true" @close="dialogError = null">
          {{ dialogError }}
        </Message>
        <label for="nombre">Nombre</label>
        <InputText id="nombre" v-model="form.nombre" class="w-full" maxlength="100" required />

        <label for="descripcion">Descripción</label>
        <Textarea id="descripcion" v-model="form.descripcion" rows="3" class="w-full" maxlength="500" required />

        <label for="tipo">Tipo</label>
        <Select
          id="tipo"
          v-model="form.tipo"
          :options="tipoOptions"
          option-label="label"
          option-value="value"
          class="w-full"
        />

        <label for="producto">Comidas incluidas</label>
        <MultiSelect
          id="producto"
          v-model="form.productoIds"
          :options="comidas"
          option-label="nombre"
          option-value="id"
          filter
          display="chip"
          auto-filter-focus
          filter-placeholder="Buscar comida"
          placeholder="Elegí las comidas activas"
          empty-filter-message="No hay comida con ese nombre"
          empty-message="No hay comida activa cargada"
          :loading="comidasLoading"
          class="w-full"
        >
          <template #option="{ option }">
            <span>{{ option.nombre }}</span>
            <small class="comida-cat">{{ option.categoria }}</small>
          </template>
        </MultiSelect>
        <p class="hint">Podés elegir todas las que quieras. Solo comida activa, y la lista se filtra mientras escribís.</p>

        <label for="alcance">Alcance</label>
        <Select
          id="alcance"
          v-model="form.alcance"
          :options="alcanceOptions"
          option-label="label"
          option-value="value"
          class="w-full"
        />

        <template v-if="form.alcance === 'Cliente'">
          <label for="compras">Cada cuántas compras cobradas</label>
          <InputText
            id="compras"
            :model-value="String(form.comprasCada)"
            type="number"
            min="1"
            step="1"
            class="w-full"
            required
            @update:model-value="form.comprasCada = Number($event ?? 0)"
          />
        </template>
        <p v-else class="hint">Aplica a todos los pedidos, con o sin cliente. No usa el múltiplo de compras.</p>

        <label for="desde">Vigente desde</label>
        <InputText id="desde" v-model="form.vigenteDesde" type="date" class="w-full" required />

        <label for="hasta">Vigente hasta</label>
        <InputText id="hasta" v-model="form.vigenteHasta" type="date" class="w-full" required />

        <div v-if="editingId" class="check-row">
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
      v-model:visible="promoCarritoAvisoVisible"
      header="Pedido aparte"
      modal
      class="promo-dialog"
      :style="{ width: 'min(440px, 95vw)' }"
      @hide="cancelarReclamoConCarrito"
    >
      <p class="confirm-copy">
        Tenés productos en el carrito de menú. La promoción se confirma en un pedido aparte, sin mezclar
        productos. Tu carrito de menú no se modifica.
      </p>
      <div class="form-actions product-form-actions">
        <Button
          type="button"
          label="Cancelar"
          severity="secondary"
          class="btn-cancelar"
          @click="cancelarReclamoConCarrito"
        />
        <Button type="button" label="Continuar" @click="confirmarReclamoConCarrito" />
      </div>
    </Dialog>

    <Dialog
      v-model:visible="promoCheckoutVisible"
      header="Pedido con promoción"
      modal
      class="promo-dialog"
      :style="{ width: 'min(480px, 95vw)' }"
    >
      <div v-if="carrito.promocionReclamada" class="promo-checkout">
        <Message
          v-if="promoCheckoutErrors.length"
          severity="error"
          :closable="true"
          @close="promoCheckoutErrors = []"
        >
          {{ promoCheckoutErrors[0] }}
        </Message>
        <ul v-if="promoCheckoutErrors.length > 1" class="promo-checkout-errores" role="alert">
          <li v-for="msg in promoCheckoutErrors" :key="msg">{{ msg }}</li>
        </ul>
        <p class="promo-checkout-nombre">{{ carrito.promocionReclamada.nombre }}</p>
        <p class="hint">
          Pedido aparte: solo esta promoción, sin productos del menú. El total se calcula con
          {{ promoCheckoutDescuentoPct }} % de descuento sobre el precio de lista de lo que incluye;
          podés pagarlo desde la app cuando el pedido esté listo.
        </p>
        <p v-if="promoCheckoutSubtotal > 0" class="promo-checkout-importe">
          Subtotal {{ formatMoney(promoCheckoutSubtotal) }} · Total estimado
          <strong>{{ formatMoney(promoCheckoutTotal) }}</strong>
        </p>
        <label for="tipoPromo">Tipo</label>
        <Select
          id="tipoPromo"
          v-model="promoCheckout.tipo"
          :options="tipoPedidoOptions"
          option-label="label"
          option-value="value"
          class="w-full"
        />
        <template v-if="promoCheckout.tipo === 'Local'">
          <label for="personasPromo">Personas</label>
          <InputNumber
            id="personasPromo"
            v-model="promoCheckout.personas"
            :min="1"
            :max="100"
            show-buttons
            class="w-full"
          />
        </template>
        <div class="form-actions product-form-actions">
          <Button
            type="button"
            label="Cancelar"
            severity="secondary"
            text
            class="btn-cancelar"
            :disabled="promoCheckoutBusy"
            @click="promoCheckoutVisible = false"
          />
          <Button
            type="button"
            label="Confirmar pedido"
            :disabled="promoCheckoutBusy"
            :loading="promoCheckoutBusy"
            @click="confirmarPedidoPromo"
          />
        </div>
      </div>
    </Dialog>

    <Dialog
      v-model:visible="confirmVisible"
      :header="confirmTitle"
      modal
      :closable="true"
      class="promo-dialog"
      :style="{ width: 'min(420px, 95vw)' }"
      @hide="cancelarBaja"
    >
      <p class="confirm-copy">{{ confirmMessage }}</p>
      <div class="form-actions product-form-actions">
        <Button
          type="button"
          label="Cancelar"
          severity="secondary"
          class="btn-cancelar"
          @click="cancelarBaja"
        />
        <Button type="button" label="Dar de baja" severity="danger" @click="confirmarBaja" />
      </div>
    </Dialog>
  </div>
</template>

<style scoped>
.promo-tabs {
  display: grid;
  grid-template-columns: repeat(2, minmax(0, 1fr));
  gap: 0.45rem;
  margin: 1rem 0 0;
  padding: 0.4rem;
  background: color-mix(in srgb, var(--patio-panel-strong) 88%, transparent);
  border: 1px solid var(--patio-line);
  border-radius: 12px;
}

.promo-tab {
  width: 100%;
  border: 2px solid var(--patio-line);
  background: var(--patio-panel);
  color: var(--patio-ink);
  border-radius: 8px;
  padding: 0.55rem 0.75rem;
  font-size: 0.95rem;
  font-weight: 700;
  text-align: center;
  cursor: pointer;
}

.promo-tab:hover {
  border-color: var(--patio-ink);
  background: var(--patio-panel-strong);
}

.promo-tab.active {
  background: var(--patio-ink);
  border-color: var(--patio-gold);
  color: var(--patio-panel-strong);
  box-shadow: 0 0 0 2px var(--patio-gold);
}

.promo-cliente {
  display: flex;
  flex-direction: column;
  gap: 0.85rem;
}

.promo-estado {
  margin: 0;
  padding: 0.9rem 1.1rem;
  background: #f5efe2;
  border: 1px solid #a99b72;
  border-radius: 12px;
  color: #27382d;
  font-weight: 600;
  line-height: 1.45;
}

.promo-card-body {
  display: flex;
  flex-wrap: wrap;
  align-items: stretch;
  gap: 0.75rem 1rem;
}

.promo-card-body .promo-beneficio {
  flex: 1 1 16rem;
}

.promo-card-compras-box {
  display: flex;
  flex-direction: column;
  align-items: stretch;
  justify-content: center;
  gap: 0.45rem;
  min-width: 10rem;
}

.promo-card-activacion {
  margin: 0;
  color: #9a4e22;
  font-size: 0.92rem;
  font-weight: 800;
  line-height: 1.35;
}

.promo-resumen-compras {
  display: flex;
  flex-direction: column;
  align-items: center;
  justify-content: center;
  min-width: 8.5rem;
  padding: 0.55rem 0.9rem 0.65rem;
  background: #27382d;
  border-radius: 12px;
  color: #f5efe2;
}

.promo-compras-numero {
  color: #e0b14a;
  font-family: var(--patio-font-display);
  font-size: 2.55rem;
  font-weight: 700;
  letter-spacing: 0.02em;
  line-height: 1;
}

.promo-compras-etiqueta {
  color: #f5efe2;
  font-size: 0.92rem;
  font-weight: 800;
  letter-spacing: 0.02em;
}

.promo-list {
  list-style: none;
  margin: 0;
  padding: 0;
  display: grid;
  gap: 0.85rem;
}

.promo-card {
  display: flex;
  flex-direction: column;
  gap: 0.7rem;
  padding: 1.15rem 1.25rem 1.05rem;
  background: #f5efe2;
  border: 1px solid #a99b72;
  border-left: 7px solid #27382d;
  border-radius: 12px;
}

.promo-card-general {
  background: #f5efe2;
  border-color: #a99b72;
  border-left-color: #27382d;
}

.promo-card-compras {
  background: #fff4d8;
  border-color: #c4a15a;
  border-left-color: #b8612a;
  box-shadow: inset 0 0 0 1px rgba(184, 97, 42, 0.12);
}

.promo-card-compras .promo-card-meta {
  border-top-color: #c4a15a;
}

.promo-card-actions {
  display: flex;
  flex-wrap: wrap;
  justify-content: flex-end;
  align-items: center;
  gap: 0.35rem 0.5rem;
  padding-top: 0.15rem;
}

.promo-card-actions :deep(.promo-btn-ya-reclamada),
.promo-card-actions :deep(.promo-btn-ya-reclamada:disabled),
.promo-card-actions :deep(.promo-btn-ya-reclamada.p-disabled),
.promo-card-actions :deep(.p-button.promo-btn-ya-reclamada),
.promo-card-actions :deep(.p-button.promo-btn-ya-reclamada:disabled) {
  background: #d9d0bf !important;
  border-color: #a99b72 !important;
  color: #4a4034 !important;
  font-weight: 800;
  opacity: 1 !important;
  cursor: not-allowed !important;
}

.promo-card-actions :deep(.promo-btn-ya-reclamada .p-button-label),
.promo-card-actions :deep(.promo-btn-ya-reclamada .p-button-icon),
.promo-card-actions :deep(.promo-btn-ya-reclamada:disabled .p-button-label),
.promo-card-actions :deep(.promo-btn-ya-reclamada:disabled .p-button-icon) {
  color: #4a4034 !important;
}

.promo-checkout {
  display: flex;
  flex-direction: column;
  gap: 0.65rem;
}

.promo-checkout-importe {
  margin: 0;
  font-weight: 700;
  color: #1c2820;
}

.promo-checkout-nombre {
  margin: 0;
  font-size: 1.05rem;
  font-weight: 800;
  color: #27382d;
}

.promo-checkout-errores {
  margin: 0;
  padding-left: 1.15rem;
  color: #9a1f1f;
  font-size: 0.92rem;
  font-weight: 700;
  line-height: 1.4;
}

.promo-card-actions :deep(.promo-btn-reclamar) {
  background: #27382d;
  border-color: #27382d;
  color: #f5efe2;
  font-weight: 800;
}

.promo-card-actions :deep(.promo-btn-reclamar:hover) {
  background: #1f2d24;
  border-color: #1f2d24;
}

.promo-card-actions :deep(.promo-btn-reclamada) {
  background: #e8dcc4;
  border-color: #a99b72;
  color: #27382d;
  font-weight: 800;
  opacity: 1;
}

.promo-card-actions :deep(.promo-btn-reclamada .p-button-label),
.promo-card-actions :deep(.promo-btn-reclamada .p-button-icon) {
  color: #27382d;
}

.promo-card-actions :deep(.promo-btn-reclamada:hover) {
  background: #ddd0b8;
  border-color: #8f8260;
  color: #1f2d24;
}

.promo-card-head {
  display: flex;
  flex-wrap: wrap;
  align-items: flex-start;
  justify-content: space-between;
  gap: 0.55rem 1rem;
}

.promo-card-title {
  margin: 0;
  flex: 1 1 14rem;
  min-width: 0;
  color: #27382d;
  font-size: 1.2rem;
  line-height: 1.3;
}

.promo-card-tags {
  display: flex;
  flex-wrap: wrap;
  justify-content: flex-end;
  gap: 0.4rem;
  margin-left: auto;
}

.promo-tag {
  display: inline-flex;
  align-items: center;
  min-height: 1.7rem;
  padding: 0.15rem 0.65rem;
  border: 1px solid #27382d;
  border-radius: 999px;
  background: #27382d;
  color: #f5efe2;
  font-size: 0.82rem;
  font-weight: 700;
  letter-spacing: 0.02em;
  white-space: nowrap;
}

.promo-tag-general {
  background: #e0b14a;
  border-color: #c4a15a;
  color: #1c2820;
}

.promo-tag-compras {
  background: #b8612a;
  border-color: #9a4e22;
  color: #fff8ef;
}

.promo-beneficio {
  display: flex;
  flex-direction: column;
  gap: 0.35rem;
  padding: 0.75rem 0.85rem;
  background: #fff8ef;
  border: 1px solid #d8c0a0;
  border-radius: 10px;
}

.promo-card-compras .promo-beneficio {
  border-color: #c4a15a;
  background: #fffaf0;
}

.promo-beneficio-titulo {
  margin: 0;
  color: #27382d;
  font-size: 0.78rem;
  font-weight: 800;
  letter-spacing: 0.06em;
  text-transform: uppercase;
}

.promo-beneficio-texto {
  margin: 0;
  color: #24160f;
  font-size: 1.02rem;
  font-weight: 700;
  line-height: 1.4;
}

.promo-card-meta {
  display: flex;
  flex-wrap: wrap;
  justify-content: space-between;
  gap: 0.35rem 1.25rem;
  margin-top: 0.1rem;
  padding-top: 0.7rem;
  border-top: 1px solid #d8c0a0;
  color: #27382d;
  font-size: 0.95rem;
  font-weight: 700;
  line-height: 1.4;
}

.comida-cat {
  margin-left: 0.5rem;
  opacity: 0.7;
}

@media (max-width: 700px) {
  .promo-card-compras-box,
  .promo-resumen-compras {
    width: 100%;
  }

  .promo-card {
    padding: 1rem 1rem 0.95rem;
  }

  .promo-card-tags {
    justify-content: flex-start;
    margin-left: 0;
  }

  .promo-card-meta {
    flex-direction: column;
  }
}

:deep(.promo-dialog .form-actions.product-form-actions) {
  display: grid;
  grid-template-columns: 1fr 1fr;
  justify-content: stretch;
  justify-items: stretch;
  gap: 0.65rem;
}

:deep(.promo-dialog .form-actions.product-form-actions .p-button) {
  width: 100%;
  min-height: 2.5rem;
  justify-content: center;
}
</style>
