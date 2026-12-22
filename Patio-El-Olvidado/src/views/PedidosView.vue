<script setup lang="ts">
import { computed, nextTick, onMounted, reactive, ref, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { useAuthStore } from '../stores/auth'
import { pedidoService } from '../services/pedidoService'
import { productoService } from '../services/productoService'
import { pagoService } from '../services/pagoService'
import { clienteService } from '../services/clienteService'
import type { Pedido, PedidoOrden, PedidoPayload, PedidoTipo, PromocionDisponible } from '../types/pedido'
import type { Producto } from '../types/producto'
import type { Pago, PagoMetodo } from '../types/pago'
import type { Cliente } from '../types/cliente'
import { formatFechaHora, ZONA_RESTAURANTE } from '../utils/fechaHora'
import Button from 'primevue/button'
import InputNumber from 'primevue/inputnumber'
import InputText from 'primevue/inputtext'
import Select from 'primevue/select'
import Dialog from 'primevue/dialog'
import Message from 'primevue/message'
import TablaListado from '../components/TablaListado.vue'
import LeyendaAcciones from '../components/LeyendaAcciones.vue'
import Column from 'primevue/column'
import Tag from 'primevue/tag'
import EncabezadoPagina from '../components/EncabezadoPagina.vue'

const auth = useAuthStore()
const route = useRoute()
const router = useRouter()
const isStaff = computed(() => auth.rol === 'Admin' || auth.rol === 'Empleado')
const isAdmin = computed(() => auth.rol === 'Admin')
const isCliente = computed(() => auth.rol === 'Cliente')
const leyendaAcciones = [{ icon: 'pi pi-pencil', label: 'Editar' }]

const pedidos = ref<Pedido[]>([])
const productos = ref<Producto[]>([])
const productosFiltro = ref<Producto[]>([])
const clientes = ref<Cliente[]>([])
const loading = ref(false)
const error = ref<string | null>(null)
const success = ref<string | null>(null)
const avisoCatalogo = ref<string | null>(null)

const filters = reactive({
  estado: 'todos' as string,
  tipo: 'todos' as string,
  clienteId: 'todos' as 'todos' | number,
  productoId: 'todos' as 'todos' | number,
  accion: 'todos' as string,
  desde: '',
  desdeHora: '',
  hasta: '',
  hastaHora: '',
  orden: 'recientes' as PedidoOrden,
})

const rangoAviso = ref<string | null>(null)
let skipFilterWatch = false

const TZ_RESTAURANTE = ZONA_RESTAURANTE

const dialogVisible = ref(false)
const editingId = ref<number | null>(null)
const form = reactive<{
  tipo: PedidoTipo
  clienteId: number | null
  personas: number | null
  promocionId: number | null
  lineas: { productoId: number | null; cantidad: number }[]
}>({
  tipo: 'Local',
  clienteId: null,
  personas: 2,
  promocionId: null,
  lineas: [{ productoId: null, cantidad: 1 }],
})
const promocionesDisponibles = ref<PromocionDisponible[]>([])
const promoAviso = ref<string | null>(null)

const cobroVisible = ref(false)
const cobroPedido = ref<Pedido | null>(null)
const cobroPagos = ref<Pago[]>([])
const cobroLoading = ref(false)
const cobroForm = reactive<{ metodo: PagoMetodo; monto: number | null }>({
  metodo: 'Efectivo',
  monto: null,
})

const pagoClienteVisible = ref(false)
const pagoClientePedido = ref<Pedido | null>(null)
const pagoClienteMetodo = ref<PagoMetodo>('Efectivo')
const pagoClienteBusy = ref(false)

const tipoOptions = [
  { label: 'Local', value: 'Local' },
  { label: 'Para llevar', value: 'ParaLlevar' },
]

const estadoOptions = [
  { label: 'Todos', value: 'todos' },
  { label: 'En preparación', value: 'EnPreparacion' },
  { label: 'Listo', value: 'Listo' },
  { label: 'Entregado', value: 'Entregado' },
  { label: 'Cobrado', value: 'Cobrado' },
  { label: 'Cancelado', value: 'Cancelado' },
]

const accionOptions = [
  { label: 'Todos', value: 'todos' },
  { label: 'Entregar', value: 'entregar' },
  { label: 'Cobrar', value: 'cobrar' },
  { label: 'Cancelar', value: 'cancelar' },
]

const metodoOptions = [
  { label: 'Efectivo', value: 'Efectivo' },
  { label: 'Tarjeta', value: 'Tarjeta' },
  { label: 'Transferencia', value: 'Transferencia' },
]

const dialogTitle = computed(() => (editingId.value ? 'Editar pedido' : 'Nuevo pedido'))

const formSubtotal = computed(() =>
  form.lineas.reduce((acc, line) => {
    const p = productos.value.find((x) => x.id === line.productoId)
    if (!p) return acc
    return acc + p.precio * (line.cantidad || 0)
  }, 0),
)

const clienteSeleccionado = computed(() =>
  form.clienteId == null ? null : clientes.value.find((c) => c.id === form.clienteId) ?? null,
)

/** Preview RN-05: Visitas % 5 == 4 → 10% */
const formDescuentoPreview = computed(() => {
  const c = clienteSeleccionado.value
  if (!c || c.visitas % 5 !== 4) return 0
  return Number((formSubtotal.value * 0.1).toFixed(2))
})

const formTotalPreview = computed(() =>
  Number((formSubtotal.value - formDescuentoPreview.value).toFixed(2)),
)

const clienteOptions = computed(() => [
  { label: 'Sin cliente (anónimo)', value: null as number | null },
  ...clientes.value.map((c) => ({
    label: `${c.nombre} · ${c.telefono} (${c.visitas} visitas)`,
    value: c.id as number | null,
  })),
])

const clienteFilterOptions = computed(() => [
  { label: 'Todos', value: 'todos' as const },
  ...clientes.value.map((c) => ({
    label: `${c.nombre} · ${c.telefono} (${c.visitas} visitas)`,
    value: c.id,
  })),
])

const productoFilterOptions = computed(() => [
  { label: 'Todos', value: 'todos' as const },
  ...productosFiltro.value.map((p) => ({
    label: p.activo ? p.nombre : `${p.nombre} (inactivo)`,
    value: p.id,
  })),
])

const etiquetaOrden = computed(() =>
  filters.orden === 'recientes' ? 'Más antiguos primero' : 'Más recientes primero',
)

const muestraCampoPersonas = computed(() => form.tipo === 'Local')

const promocionOptions = computed(() => [
  { label: 'Sin promoción', value: null as number | null },
  ...promocionesDisponibles.value.map((p) => ({
    label:
      p.alcance === 'General'
        ? `${p.nombre} · General · ${p.tipo}`
        : `${p.nombre} · cada ${p.comprasCada} · ${p.tipo}`,
    value: p.id as number | null,
  })),
])

/** Pedidos donde la acción de staff se puede ejecutar ahora. AND con el listado ya filtrado por API. */
const pedidosVisibles = computed(() => {
  if (!isStaff.value || filters.accion === 'todos') return pedidos.value
  return pedidos.value.filter((p) => {
    switch (filters.accion) {
      case 'entregar':
        return p.estado === 'Listo'
      case 'cancelar':
        return p.estado === 'EnPreparacion' || p.estado === 'Listo'
      case 'cobrar':
        return (p.estado === 'Listo' || p.estado === 'Entregado') && Number(p.saldo) > 0.01
      default:
        return true
    }
  })
})

const cobroPagado = computed(() =>
  cobroPagos.value
    .filter((p) => p.estado === 'Completado')
    .reduce((acc, p) => acc + Number(p.monto), 0),
)

const cobroSaldo = computed(() => {
  if (!cobroPedido.value) return 0
  return Math.max(0, Number(cobroPedido.value.total) - cobroPagado.value)
})

function money(n: number) {
  return Number(n).toLocaleString('es-AR', { style: 'currency', currency: 'ARS' })
}

function parseYmd(ymd: string): { y: number; m: number; d: number } | null {
  const match = /^(\d{4})-(\d{2})-(\d{2})$/.exec(ymd.trim())
  if (!match) return null
  return { y: Number(match[1]), m: Number(match[2]), d: Number(match[3]) }
}

/** Offset de `timeZone` en el instante `utcMs`, en minutos al este de UTC. */
function tzOffsetMinutes(utcMs: number, timeZone: string): number {
  const parts = new Intl.DateTimeFormat('en-US', {
    timeZone,
    year: 'numeric',
    month: '2-digit',
    day: '2-digit',
    hour: '2-digit',
    minute: '2-digit',
    second: '2-digit',
    hourCycle: 'h23',
  }).formatToParts(new Date(utcMs))
  const get = (type: Intl.DateTimeFormatPartTypes) =>
    Number(parts.find((p) => p.type === type)?.value)
  let hour = get('hour')
  if (hour === 24) hour = 0
  const asUtc = Date.UTC(get('year'), get('month') - 1, get('day'), hour, get('minute'), get('second'))
  const utcSeconds = utcMs - (utcMs % 1000)
  return (asUtc - utcSeconds) / 60000
}

/** Instant UTC de un civil local en San Francisco, Córdoba (sin parsear YYYY-MM-DD como UTC). */
function civilBaToUtcMs(ymd: string, hour: number, minute: number, second: number, ms: number): number {
  const parsed = parseYmd(ymd)
  if (!parsed) return Number.NaN
  const guess = Date.UTC(parsed.y, parsed.m - 1, parsed.d, hour, minute, second, ms)
  const offset = tzOffsetMinutes(guess, TZ_RESTAURANTE)
  let utc = guess - offset * 60000
  const offset2 = tzOffsetMinutes(utc, TZ_RESTAURANTE)
  if (offset2 !== offset) utc = guess - offset2 * 60000
  return utc
}

function parseHm(hm: string): { h: number; m: number } | null {
  const match = /^(\d{2}):(\d{2})/.exec(hm.trim())
  if (!match) return null
  const h = Number(match[1])
  const m = Number(match[2])
  if (h > 23 || m > 59) return null
  return { h, m }
}

function instanteDesdeBaMs(): number | null {
  if (!filters.desde) return null
  const hora = filters.desdeHora ? parseHm(filters.desdeHora) : null
  const utc = hora
    ? civilBaToUtcMs(filters.desde, hora.h, hora.m, 0, 0)
    : civilBaToUtcMs(filters.desde, 0, 0, 0, 0)
  return Number.isNaN(utc) ? null : utc
}

function instanteHastaBaMs(): number | null {
  if (!filters.hasta) return null
  const hora = filters.hastaHora ? parseHm(filters.hastaHora) : null
  const utc = hora
    ? civilBaToUtcMs(filters.hasta, hora.h, hora.m, 59, 999)
    : civilBaToUtcMs(filters.hasta, 23, 59, 59, 999)
  return Number.isNaN(utc) ? null : utc
}

function isoFromMs(utc: number | null): string | undefined {
  if (utc == null) return undefined
  return new Date(utc).toISOString()
}

function horaSinFecha() {
  return Boolean((filters.desdeHora && !filters.desde) || (filters.hastaHora && !filters.hasta))
}

function rangoFechasInvalido() {
  const desdeMs = instanteDesdeBaMs()
  const hastaMs = instanteHastaBaMs()
  return desdeMs != null && hastaMs != null && hastaMs < desdeMs
}

function estadoSeverity(estado: string) {
  switch (estado) {
    case 'EnPreparacion':
      return 'warn'
    case 'Listo':
      return 'info'
    case 'Entregado':
      return 'success'
    case 'Cobrado':
      return 'success'
    case 'Cancelado':
      return 'danger'
    default:
      return 'secondary'
  }
}

function etiquetaPersonasPedido(p: Pedido) {
  if (p.tipo !== 'Local') return null
  if (p.personas == null) return 'Sin personas'
  return p.personas === 1 ? '1 persona' : `${p.personas} personas`
}

function estadoLabel(estado: string) {
  switch (estado) {
    case 'EnPreparacion':
      return 'En preparación'
    case 'ParaLlevar':
      return 'Para llevar'
    case 'Cobrado':
      return 'Cobrado'
    default:
      return estado
  }
}

async function loadProductos() {
  const { data } = await productoService.list({ soloActivos: true })
  productos.value = data
}

async function loadProductosFiltro() {
  try {
    const { data } = await productoService.list({ soloActivos: false })
    productosFiltro.value = data
    avisoCatalogo.value = null
  } catch {
    productosFiltro.value = []
    filters.productoId = 'todos'
    avisoCatalogo.value = 'No se pudo cargar el catálogo de productos.'
  }
}

async function loadClientes() {
  if (!isStaff.value) return
  try {
    const { data } = await clienteService.list({ activo: true })
    clientes.value = data
  } catch {
    /* selector opcional */
  }
}

async function load() {
  if (horaSinFecha()) {
    rangoAviso.value = 'Indicá la fecha si completás la hora.'
    pedidos.value = []
    loading.value = false
    return
  }
  if (rangoFechasInvalido()) {
    rangoAviso.value = 'Hasta debe ser mayor o igual a Desde.'
    pedidos.value = []
    loading.value = false
    return
  }
  rangoAviso.value = null
  loading.value = true
  error.value = null
  try {
    const { data } = await pedidoService.list(
      isCliente.value
        ? { orden: 'recientes' }
        : {
            estado: filters.estado !== 'todos' ? filters.estado : undefined,
            tipo: filters.tipo !== 'todos' ? filters.tipo : undefined,
            clienteId:
              isStaff.value && filters.clienteId !== 'todos' ? filters.clienteId : undefined,
            productoId: filters.productoId !== 'todos' ? filters.productoId : undefined,
            orden: filters.orden,
            desde: isoFromMs(instanteDesdeBaMs()),
            hasta: isoFromMs(instanteHastaBaMs()),
          },
    )
    pedidos.value = data
  } catch (e: unknown) {
    error.value =
      (e as { response?: { data?: { message?: string } } })?.response?.data?.message ??
      'No se pudieron cargar los pedidos.'
  } finally {
    loading.value = false
  }
}

function toggleOrden() {
  filters.orden = filters.orden === 'recientes' ? 'antiguos' : 'recientes'
}

async function limpiarFiltros() {
  skipFilterWatch = true
  filters.estado = 'todos'
  filters.tipo = 'todos'
  filters.clienteId = 'todos'
  filters.productoId = 'todos'
  filters.accion = 'todos'
  filters.desde = ''
  filters.desdeHora = ''
  filters.hasta = ''
  filters.hastaHora = ''
  filters.orden = 'recientes'
  rangoAviso.value = null
  await nextTick()
  skipFilterWatch = false
  await load()
}

async function loadPromocionesDisponibles() {
  if (!isStaff.value || !dialogVisible.value) return
  promoAviso.value = null
  try {
    const { data } = await pedidoService.promocionesDisponibles(form.clienteId)
    promocionesDisponibles.value = data
    if (form.promocionId != null && !data.some((p) => p.id === form.promocionId)) {
      form.promocionId = null
      promoAviso.value = 'La promoción elegida ya no está disponible para este cliente.'
    }
  } catch (e: unknown) {
    promocionesDisponibles.value = []
    promoAviso.value =
      (e as { response?: { data?: { message?: string } } })?.response?.data?.message ??
      'No se pudieron cargar las promociones.'
  }
}

function openCreate() {
  editingId.value = null
  form.tipo = 'Local'
  form.clienteId = null
  form.personas = 2
  form.promocionId = null
  promoAviso.value = null
  form.lineas = [{ productoId: null, cantidad: 1 }]
  dialogVisible.value = true
}

function openEdit(p: Pedido) {
  if (p.estado !== 'EnPreparacion') return
  editingId.value = p.id
  form.tipo = (p.tipo as PedidoTipo) || 'Local'
  form.clienteId = p.clienteId
  form.personas = p.tipo === 'Local' ? p.personas : null
  form.promocionId = p.promocionId
  promoAviso.value = null
  form.lineas = p.detalles.map((d) => ({
    productoId: d.productoId,
    cantidad: d.cantidad,
  }))
  dialogVisible.value = true
}

function addLinea() {
  form.lineas.push({ productoId: null, cantidad: 1 })
}

function removeLinea(idx: number) {
  if (form.lineas.length <= 1) return
  form.lineas.splice(idx, 1)
}

function buildPayload(): PedidoPayload | null {
  const detalles = form.lineas
    .filter((l) => l.productoId && l.cantidad > 0)
    .map((l) => ({ productoId: l.productoId as number, cantidad: l.cantidad }))
  if (!detalles.length) {
    error.value = 'Agregá al menos un producto.'
    return null
  }
  if (form.tipo === 'Local') {
    if (form.personas == null) {
      error.value = 'El pedido Local requiere la cantidad de personas.'
      return null
    }
    if (form.personas < 1 || form.personas > 100) {
      error.value = 'Personas debe estar entre 1 y 100.'
      return null
    }
    return {
      tipo: form.tipo,
      clienteId: form.clienteId,
      personas: form.personas,
      promocionId: isStaff.value ? form.promocionId : null,
      detalles,
    }
  }
  return {
    tipo: form.tipo,
    clienteId: form.clienteId,
    promocionId: isStaff.value ? form.promocionId : null,
    detalles,
  }
}

async function save() {
  error.value = null
  success.value = null
  const payload = buildPayload()
  if (!payload) return
  try {
    if (editingId.value) {
      await pedidoService.update(editingId.value, payload)
      success.value = 'Pedido actualizado.'
    } else {
      await pedidoService.create(payload)
      success.value = 'Pedido creado.'
    }
    dialogVisible.value = false
    await load()
  } catch (e: unknown) {
    const status = (e as { response?: { status?: number; data?: { message?: string } } })?.response
      ?.status
    const msg = (e as { response?: { data?: { message?: string } } })?.response?.data?.message
    if (status === 409) {
      error.value = msg ?? 'No se puede modificar el pedido en este estado.'
    } else {
      error.value = msg ?? 'No se pudo guardar el pedido.'
    }
  }
}

async function cambiarEstado(p: Pedido, estado: 'Listo' | 'Entregado' | 'Cancelado') {
  error.value = null
  success.value = null
  try {
    await pedidoService.cambiarEstado(p.id, { estado })
    success.value = `Pedido #${p.id} → ${estadoLabel(estado)}.`
    await load()
  } catch (e: unknown) {
    const status = (e as { response?: { status?: number; data?: { message?: string } } })?.response
      ?.status
    const msg = (e as { response?: { data?: { message?: string } } })?.response?.data?.message
    if (status === 403) {
      error.value = msg ?? 'No tenés permiso para ese cambio de estado.'
    } else if (status === 409) {
      error.value = msg ?? 'Transición de estado no permitida.'
    } else {
      error.value = msg ?? 'No se pudo cambiar el estado.'
    }
  }
}

function canEdit(p: Pedido) {
  return isStaff.value && p.estado === 'EnPreparacion'
}

function canCancel(p: Pedido) {
  return p.estado === 'EnPreparacion' || (isStaff.value && p.estado === 'Listo')
}

function canCobrar(p: Pedido) {
  return (
    isStaff.value &&
    (p.estado === 'Listo' || p.estado === 'Entregado') &&
    Number(p.saldo) > 0.01
  )
}

function canPagarCliente(p: Pedido) {
  return (
    isCliente.value &&
    (p.estado === 'EnPreparacion' || p.estado === 'Listo' || p.estado === 'Entregado') &&
    Number(p.saldo) > 0.01
  )
}

function onNuevoPedido() {
  if (isCliente.value) {
    void router.push('/menu')
    return
  }
  openCreate()
}

function openPagoCliente(p: Pedido) {
  if (!canPagarCliente(p)) return
  pagoClientePedido.value = p
  pagoClienteMetodo.value = 'Efectivo'
  pagoClienteVisible.value = true
}

async function pagarSaldoCliente() {
  if (!pagoClientePedido.value) return
  const saldo = Number(pagoClientePedido.value.saldo)
  if (!(saldo > 0.01)) {
    error.value = 'El pedido no tiene saldo pendiente.'
    return
  }
  pagoClienteBusy.value = true
  error.value = null
  success.value = null
  try {
    await pagoService.create({
      pedidoId: pagoClientePedido.value.id,
      metodo: pagoClienteMetodo.value,
      monto: Number(saldo.toFixed(2)),
    })
    success.value = `Pedido #${pagoClientePedido.value.id} cobrado.`
    pagoClienteVisible.value = false
    await load()
  } catch (e: unknown) {
    const msg = (e as { response?: { data?: { message?: string } } })?.response?.data?.message
    error.value = msg ?? 'No se pudo registrar el pago.'
  } finally {
    pagoClienteBusy.value = false
  }
}

function aplicarAvisoRuta() {
  const aviso = typeof route.query.aviso === 'string' ? route.query.aviso : ''
  const detalle = typeof route.query.detalle === 'string' ? route.query.detalle : ''
  if (aviso === 'confirmado') success.value = 'Pedido confirmado. Quedó en preparación.'
  else if (aviso === 'cobrado') success.value = 'Pedido cobrado.'
  else if (aviso === 'cobro-fallido') {
    error.value = detalle || 'El pedido quedó en preparación. Podés reintentar el pago.'
  }
  if (aviso) {
    void router.replace({ path: '/pedidos' })
  }
}

function canVerPagos(p: Pedido) {
  return isAdmin.value && p.estado === 'Cobrado'
}

const cobroSoloConsulta = computed(
  () => cobroPedido.value?.estado === 'Cobrado' || cobroSaldo.value <= 0.01,
)

async function openCobro(p: Pedido) {
  if (!canCobrar(p) && !canVerPagos(p)) return
  cobroPedido.value = p
  cobroForm.metodo = 'Efectivo'
  cobroForm.monto = null
  cobroVisible.value = true
  cobroLoading.value = true
  error.value = null
  try {
    const { data } = await pagoService.listByPedido(p.id)
    cobroPagos.value = data
    const saldo = Math.max(
      0,
      Number(p.total) -
        data.filter((x) => x.estado === 'Completado').reduce((a, x) => a + Number(x.monto), 0),
    )
    cobroForm.monto = saldo > 0 ? Number(saldo.toFixed(2)) : null
  } catch (e: unknown) {
    error.value =
      (e as { response?: { data?: { message?: string } } })?.response?.data?.message ??
      'No se pudieron cargar los pagos.'
    cobroVisible.value = false
  } finally {
    cobroLoading.value = false
  }
}

async function registrarPago() {
  if (cobroSoloConsulta.value) return
  if (!cobroPedido.value || !cobroForm.monto || cobroForm.monto <= 0) {
    error.value = 'Indicá un monto válido.'
    return
  }
  error.value = null
  success.value = null
  cobroLoading.value = true
  try {
    await pagoService.create({
      pedidoId: cobroPedido.value.id,
      metodo: cobroForm.metodo,
      monto: cobroForm.monto,
    })
    success.value = `Pago registrado en pedido #${cobroPedido.value.id}.`
    const { data } = await pagoService.listByPedido(cobroPedido.value.id)
    cobroPagos.value = data
    const saldo = Math.max(
      0,
      Number(cobroPedido.value.total) -
        data.filter((x) => x.estado === 'Completado').reduce((a, x) => a + Number(x.monto), 0),
    )
    cobroForm.monto = saldo > 0 ? Number(saldo.toFixed(2)) : null
    await load()
    const pedidoId = cobroPedido.value.id
    const actualizado = pedidos.value.find((x) => x.id === pedidoId)
    if (actualizado) cobroPedido.value = actualizado
  } catch (e: unknown) {
    const status = (e as { response?: { status?: number; data?: { message?: string } } })?.response
      ?.status
    const msg = (e as { response?: { data?: { message?: string } } })?.response?.data?.message
    if (status === 409) {
      error.value = msg ?? 'El pago supera el total pendiente del pedido.'
    } else {
      error.value = msg ?? 'No se pudo registrar el pago.'
    }
  } finally {
    cobroLoading.value = false
  }
}

async function anularPago(pago: Pago) {
  if (!isAdmin.value || pago.estado !== 'Completado') return
  error.value = null
  success.value = null
  cobroLoading.value = true
  try {
    await pagoService.anular(pago.id)
    success.value = `Pago #${pago.id} anulado.`
    if (cobroPedido.value) {
      const { data } = await pagoService.listByPedido(cobroPedido.value.id)
      cobroPagos.value = data
      const saldo = Math.max(
        0,
        Number(cobroPedido.value.total) -
          data.filter((x) => x.estado === 'Completado').reduce((a, x) => a + Number(x.monto), 0),
      )
      cobroForm.monto = saldo > 0 ? Number(saldo.toFixed(2)) : null
    }
    await load()
    if (cobroPedido.value) {
      const actualizado = pedidos.value.find((x) => x.id === cobroPedido.value!.id)
      if (actualizado) cobroPedido.value = actualizado
    }
  } catch (e: unknown) {
    const msg = (e as { response?: { data?: { message?: string } } })?.response?.data?.message
    error.value = msg ?? 'No se pudo anular el pago.'
  } finally {
    cobroLoading.value = false
  }
}

watch(
  () =>
    [
      filters.estado,
      filters.tipo,
      filters.clienteId,
      filters.productoId,
      filters.desde,
      filters.desdeHora,
      filters.hasta,
      filters.hastaHora,
      filters.orden,
    ] as const,
  async (next, prev) => {
    if (skipFilterWatch) return
    let clearedHour = false
    if (prev?.[4] && !next[4] && filters.desdeHora) {
      skipFilterWatch = true
      filters.desdeHora = ''
      clearedHour = true
    }
    if (prev?.[6] && !next[6] && filters.hastaHora) {
      skipFilterWatch = true
      filters.hastaHora = ''
      clearedHour = true
    }
    if (clearedHour) {
      await nextTick()
      skipFilterWatch = false
    }
    void load()
  },
)

watch(
  () => form.tipo,
  (tipo) => {
    if (tipo !== 'Local') {
      form.personas = null
      return
    }
    if (form.personas == null && editingId.value == null) form.personas = 2
  },
)

watch(dialogVisible, (open) => {
  if (open) void loadPromocionesDisponibles()
})

watch(
  () => form.clienteId,
  () => {
    if (dialogVisible.value) void loadPromocionesDisponibles()
  },
)

onMounted(async () => {
  try {
    await loadProductos()
  } catch {
    /* listado de productos puede fallar; el alta lo mostrará */
  }
  if (isStaff.value) await loadProductosFiltro()
  await loadClientes()
  await load()
  aplicarAvisoRuta()
})
</script>

<template>
  <div class="menu-page pedidos-page">
    <EncabezadoPagina titulo="Pedidos">
      <template #descripcion>
        <p>{{ isCliente ? 'Tus pedidos' : 'Local y para llevar · Cobro' }}</p>
      </template>
      <RouterLink to="/dashboard" class="back-link">← Menú principal</RouterLink>
      <RouterLink v-if="isStaff" to="/caja" class="back-link">Caja del día</RouterLink>
      <Button class="btn-nuevo-pedido" label="Nuevo pedido" icon="pi pi-plus" @click="onNuevoPedido" />
    </EncabezadoPagina>

    <Message v-if="error" severity="error" :closable="true" @close="error = null">{{ error }}</Message>
    <Message v-if="avisoCatalogo" severity="warn" :closable="true" @close="avisoCatalogo = null">{{
      avisoCatalogo
    }}</Message>
    <Message v-if="rangoAviso" severity="warn" :closable="true" @close="rangoAviso = null">{{
      rangoAviso
    }}</Message>
    <Message v-if="success" severity="success" :closable="true" @close="success = null">{{
      success
    }}</Message>

    <section v-if="isStaff" class="filters">
      <div class="filter-field">
        <label for="estado">Estado</label>
        <Select
          id="estado"
          v-model="filters.estado"
          :options="estadoOptions"
          option-label="label"
          option-value="value"
          class="w-full"
        />
      </div>
      <div class="filter-field">
        <label for="tipo">Tipo</label>
        <Select
          id="tipo"
          v-model="filters.tipo"
          :options="[{ label: 'Todos', value: 'todos' }, ...tipoOptions]"
          option-label="label"
          option-value="value"
          class="w-full"
        />
      </div>
      <div v-if="isStaff" class="filter-field">
        <label for="clienteFiltro">Cliente</label>
        <Select
          id="clienteFiltro"
          v-model="filters.clienteId"
          :options="clienteFilterOptions"
          option-label="label"
          option-value="value"
          class="w-full"
          filter
        />
      </div>
      <div v-if="isStaff" class="filter-field">
        <label for="accion">Acción</label>
        <Select
          id="accion"
          v-model="filters.accion"
          :options="accionOptions"
          option-label="label"
          option-value="value"
          class="w-full"
        />
      </div>
      <div class="filter-field">
        <label for="productoFiltro">Producto</label>
        <Select
          id="productoFiltro"
          v-model="filters.productoId"
          :options="productoFilterOptions"
          option-label="label"
          option-value="value"
          class="w-full"
          filter
        />
      </div>
      <div class="filter-field filter-fecha-hora">
        <label for="desde">Desde</label>
        <div class="fecha-hora-pair">
          <InputText id="desde" v-model="filters.desde" type="date" class="w-full" />
          <InputText
            id="desdeHora"
            v-model="filters.desdeHora"
            type="time"
            class="w-full"
            aria-label="Hora desde"
          />
        </div>
      </div>
      <div class="filter-field filter-fecha-hora">
        <label for="hasta">Hasta</label>
        <div class="fecha-hora-pair">
          <InputText id="hasta" v-model="filters.hasta" type="date" class="w-full" />
          <InputText
            id="hastaHora"
            v-model="filters.hastaHora"
            type="time"
            class="w-full"
            aria-label="Hora hasta"
          />
        </div>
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
        <Button
          :label="etiquetaOrden"
          icon="pi pi-sort-alt"
          severity="secondary"
          outlined
          :disabled="loading"
          @click="toggleOrden"
        />
      </div>
      <LeyendaAcciones :items="leyendaAcciones" />
    </section>

    <TablaListado :value="pedidosVisibles" :loading="loading" data-key="id">
      <Column v-if="isStaff" field="id" header="#" style="width: 4rem" />
      <Column header="Tipo">
        <template #body="{ data }">
          {{ data.tipo === 'ParaLlevar' ? 'Para llevar' : data.tipo }}
        </template>
      </Column>
      <Column header="Estado">
        <template #body="{ data }">
          <Tag :value="estadoLabel(data.estado)" :severity="estadoSeverity(data.estado)" />
        </template>
      </Column>
      <Column header="Total">
        <template #body="{ data }">
          <span>{{ money(data.total) }}</span>
          <Tag
            v-if="data.descuentoMonto && data.descuentoMonto > 0"
            class="ml-tag"
            :value="`−${money(data.descuentoMonto)}`"
            severity="success"
          />
        </template>
      </Column>
      <Column header="Fecha">
        <template #body="{ data }">
          {{ formatFechaHora(data.fechaCreacion) }}
        </template>
      </Column>
      <Column header="Pedido">
        <template #body="{ data }">
          <div v-if="etiquetaPersonasPedido(data)" class="pedido-mesa">{{ etiquetaPersonasPedido(data) }}</div>
          <ul class="lineas-mini">
            <li v-for="d in data.detalles" :key="d.id">
              {{ d.cantidad }}× {{ d.productoNombre || `#${d.productoId}` }}
            </li>
          </ul>
          <div v-if="isStaff && data.promocionNombre" class="pedido-mesa">
            Promo: {{ data.promocionNombre }}
          </div>
        </template>
      </Column>
      <Column header="Acciones" style="width: 16rem">
        <template #body="{ data }">
          <div class="row-actions">
            <Button
              v-if="canEdit(data)"
              icon="pi pi-pencil"
              text
              rounded
              aria-label="Editar"
              @click="openEdit(data)"
            />
            <Button
              v-if="isStaff && data.estado === 'EnPreparacion'"
              label="Listo"
              size="small"
              severity="info"
              text
              @click="cambiarEstado(data, 'Listo')"
            />
            <Button
              v-if="isStaff && data.estado === 'Listo'"
              label="Entregar"
              size="small"
              severity="success"
              text
              @click="cambiarEstado(data, 'Entregado')"
            />
            <Button
              v-if="canCobrar(data)"
              label="Cobrar"
              size="small"
              severity="help"
              text
              @click="openCobro(data)"
            />
            <Button
              v-if="canPagarCliente(data)"
              label="Pagar"
              size="small"
              severity="help"
              text
              @click="openPagoCliente(data)"
            />
            <Button
              v-if="canVerPagos(data)"
              label="Pagos"
              size="small"
              severity="help"
              text
              @click="openCobro(data)"
            />
            <Button
              v-if="canCancel(data)"
              label="Cancelar"
              size="small"
              severity="danger"
              text
              class="btn-cancelar"
              @click="cambiarEstado(data, 'Cancelado')"
            />
          </div>
        </template>
      </Column>
      <template #empty>No hay pedidos para mostrar.</template>
    </TablaListado>

    <p v-if="isCliente" class="hint">
      Como cliente solo ves tus propios pedidos. No podés editarlos: cancelá el pedido y creá uno
      nuevo desde el menú. Podés cancelar mientras estén en preparación. Podés pagar el saldo
      completo de un pedido propio pendiente.
    </p>

    <Dialog
      v-if="isStaff"
      v-model:visible="dialogVisible"
      :header="dialogTitle"
      modal
      :style="{ width: 'min(560px, 95vw)' }"
    >
      <form class="product-form" @submit.prevent="save">
        <label for="tipoPedido">Tipo</label>
        <Select
          id="tipoPedido"
          v-model="form.tipo"
          :options="tipoOptions"
          option-label="label"
          option-value="value"
          class="w-full"
        />

        <template v-if="muestraCampoPersonas">
          <label for="personasPedido">Personas</label>
          <InputNumber
            id="personasPedido"
            v-model="form.personas"
            :min="1"
            :max="100"
            show-buttons
            class="w-full"
            placeholder="Cantidad de personas"
          />
        </template>

        <template v-if="isStaff">
          <label for="clientePedido">Cliente (fidelización)</label>
          <Select
            id="clientePedido"
            v-model="form.clienteId"
            :options="clienteOptions"
            option-label="label"
            option-value="value"
            class="w-full"
            filter
            show-clear
            placeholder="Sin cliente"
          />
          <p v-if="formDescuentoPreview > 0" class="descuento-preview">
            Descuento 10% estimado −{{ money(formDescuentoPreview) }} → total
            {{ money(formTotalPreview) }}
          </p>

          <label for="promocionPedido">Promoción</label>
          <Select
            id="promocionPedido"
            v-model="form.promocionId"
            :options="promocionOptions"
            option-label="label"
            option-value="value"
            class="w-full"
            filter
            placeholder="Sin promoción"
          />
          <p v-if="promoAviso" class="descuento-preview">{{ promoAviso }}</p>
          <p class="hint">
            Generales para cualquier pedido. Las demás, solo si este cliente ya las tiene disponibles.
            No modifica el total.
          </p>
        </template>

        <div class="lineas-editor">
          <div v-for="(line, idx) in form.lineas" :key="idx" class="linea-row">
            <Select
              v-model="line.productoId"
              :options="productos"
              option-label="nombre"
              option-value="id"
              placeholder="Producto"
              class="w-full"
              filter
            />
            <InputNumber v-model="line.cantidad" :min="1" show-buttons class="qty" />
            <Button
              type="button"
              icon="pi pi-trash"
              severity="danger"
              text
              rounded
              :disabled="form.lineas.length <= 1"
              @click="removeLinea(idx)"
            />
          </div>
          <Button
            type="button"
            class="btn-agregar-pedido"
            label="Agregar pedido"
            icon="pi pi-plus"
            @click="addLinea"
          />
        </div>

        <p class="subtotal-preview"><strong>Subtotal estimado:</strong> {{ money(formSubtotal) }}</p>
        <p v-if="formDescuentoPreview > 0" class="subtotal-preview">
          <strong>Total estimado (con descuento):</strong> {{ money(formTotalPreview) }}
        </p>

        <div class="form-actions pedido-form-actions">
          <Button type="button" label="Cancelar" severity="secondary" text class="btn-cancelar" @click="dialogVisible = false" />
          <Button type="submit" label="Guardar" />
        </div>
      </form>
    </Dialog>

    <Dialog
      v-model:visible="cobroVisible"
      :header="
        cobroPedido
          ? cobroPedido.estado === 'Cobrado'
            ? `Pagos pedido #${cobroPedido.id}`
            : `Cobrar pedido #${cobroPedido.id}`
          : 'Cobrar'
      "
      modal
      :style="{ width: 'min(520px, 95vw)' }"
    >
      <div v-if="cobroPedido" class="cobro-panel">
        <p>
          Total pedido: <strong>{{ money(cobroPedido.total) }}</strong> · Pagado:
          <strong>{{ money(cobroPagado) }}</strong> · Saldo:
          <strong>{{ money(cobroSaldo) }}</strong>
        </p>

        <ul v-if="cobroPagos.length" class="pagos-lista">
          <li v-for="pago in cobroPagos" :key="pago.id">
            <span>
              #{{ pago.id }} · {{ pago.metodo }} · {{ money(pago.monto) }} ·
              {{ pago.estado }}
            </span>
            <Button
              v-if="isAdmin && pago.estado === 'Completado'"
              label="Anular"
              size="small"
              severity="danger"
              text
              :loading="cobroLoading"
              @click="anularPago(pago)"
            />
          </li>
        </ul>
        <p v-else class="hint">Sin pagos registrados.</p>

        <form
          v-if="!cobroSoloConsulta && cobroSaldo > 0.01"
          class="product-form"
          @submit.prevent="registrarPago"
        >
          <label for="metodoPago">Método</label>
          <Select
            id="metodoPago"
            v-model="cobroForm.metodo"
            :options="metodoOptions"
            option-label="label"
            option-value="value"
            class="w-full"
          />
          <label for="montoPago">Monto</label>
          <InputNumber
            id="montoPago"
            v-model="cobroForm.monto"
            mode="currency"
            currency="ARS"
            locale="es-AR"
            :min="0.01"
            class="w-full"
          />
          <div class="form-actions">
            <Button type="button" label="Cerrar" severity="secondary" text @click="cobroVisible = false" />
            <Button type="submit" label="Registrar pago" :loading="cobroLoading" />
          </div>
        </form>
        <div v-else class="form-actions">
          <p class="hint">Pedido saldado.</p>
          <Button type="button" label="Cerrar" @click="cobroVisible = false" />
        </div>
      </div>
    </Dialog>

    <Dialog
      v-if="isCliente"
      v-model:visible="pagoClienteVisible"
      :header="pagoClientePedido ? `Pagar pedido #${pagoClientePedido.id}` : 'Pagar'"
      modal
      :style="{ width: 'min(420px, 95vw)' }"
    >
      <form v-if="pagoClientePedido" class="product-form" @submit.prevent="pagarSaldoCliente">
        <p>
          Saldo a pagar: <strong>{{ money(pagoClientePedido.saldo) }}</strong>
        </p>
        <label for="metodoPagoCliente">Método</label>
        <Select
          id="metodoPagoCliente"
          v-model="pagoClienteMetodo"
          :options="metodoOptions"
          option-label="label"
          option-value="value"
          class="w-full"
        />
        <div class="form-actions">
          <Button
            type="button"
            label="Cerrar"
            severity="secondary"
            text
            @click="pagoClienteVisible = false"
          />
          <Button type="submit" label="Pagar saldo completo" :loading="pagoClienteBusy" />
        </div>
      </form>
    </Dialog>
  </div>
</template>
