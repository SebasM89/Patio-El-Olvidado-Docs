<script setup lang="ts">
import { computed, nextTick, onMounted, onUnmounted, reactive, ref, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { useAuthStore } from '../stores/auth'
import { usuarioService } from '../services/usuarioService'
import { empleadoService } from '../services/empleadoService'
import { proveedorService } from '../services/proveedorService'
import { clienteService } from '../services/clienteService'
import type { RolCatalogo, Usuario, UsuarioPayload, UsuarioResumen } from '../types/usuario'
import type { Empleado, PuestoCatalogo } from '../types/empleado'
import type { Proveedor } from '../types/proveedor'
import type { HistorialConsumoItem } from '../types/cliente'
import { formatFechaHora } from '../utils/fechaHora'
import { emailNormalizado, emailOcupado, telefonoClave, telefonoOcupado } from '../utils/unicidadContacto'
import FichaEmpleadoDialog from '../components/FichaEmpleadoDialog.vue'
import FichaCuentaDialog from '../components/FichaCuentaDialog.vue'
import FichaProveedorDialog from '../components/FichaProveedorDialog.vue'
import EncabezadoPagina from '../components/EncabezadoPagina.vue'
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
import Select from 'primevue/select'

const TODOS = 'todos'
const ROL_PROVEEDOR = 'Proveedor'
const ROL_CLIENTE = 'Cliente'

const leyendaAcciones = [
  { icon: 'pi pi-id-card', label: 'Ficha' },
  { icon: 'pi pi-history', label: 'Historial' },
  { icon: 'pi pi-ban', label: 'Desactivar' },
  { icon: 'pi pi-check', label: 'Activar' },
]
const leyendaFichas = [{ icon: 'pi pi-id-card', label: 'Ficha' }]

type FilaListado = {
  clave: string
  tipo: 'usuario' | 'proveedor'
  id: number
  nombre: string
  email: string
  rolNombre: string
  estado: string
  clienteId: number | null
  visitas: number | null
  usuario?: Usuario
  proveedor?: Proveedor
}

const auth = useAuthStore()
const route = useRoute()
const router = useRouter()
const isAdmin = computed(() => auth.rol === 'Admin')

const usuarios = ref<Usuario[]>([])
const proveedores = ref<Proveedor[]>([])
const filas = ref<FilaListado[]>([])
const roles = ref<RolCatalogo[]>([])
const puestos = ref<PuestoCatalogo[]>([])
const empleados = ref<Empleado[]>([])
const fichasSinCuenta = ref<Empleado[]>([])
const loading = ref(false)
const fichasLoading = ref(false)
const error = ref<string | null>(null)
const success = ref<string | null>(null)
const dialogError = ref<string | null>(null)
const saving = ref(false)

const filters = reactive({
  q: '',
  rol: TODOS,
  estado: TODOS,
})

const fichasFilters = reactive({
  q: '',
  soloActivos: true,
})

const dialogVisible = ref(false)
const categoriaAlta = ref<number | typeof ROL_PROVEEDOR | null>(null)
const proveedorForm = reactive({
  nombre: '',
  contacto: '',
  telefono: '',
  email: '',
  notas: '',
  activo: true,
})
const resumenVisible = ref(false)
const resumenLoading = ref(false)
const resumenError = ref<string | null>(null)
const resumen = ref<UsuarioResumen | null>(null)
const resumenUsuario = ref<Usuario | null>(null)
const fichaVisible = ref(false)
const fichaCuentaVisible = ref(false)
const fichaProveedorVisible = ref(false)
const fichaEmpleado = ref<Empleado | null>(null)
const fichaUsuario = ref<Usuario | null>(null)
const fichaProveedor = ref<Proveedor | null>(null)
const historialVisible = ref(false)
const historialNombre = ref('')
const historialItems = ref<HistorialConsumoItem[]>([])
const historialLoading = ref(false)
const confirmVisible = ref(false)
const pendingEstado = ref<{ fila: FilaListado; estado: 'Activo' | 'Inactivo' } | null>(null)
const fichasSection = ref<HTMLElement | null>(null)
const form = reactive({
  nombre: '',
  email: '',
  password: '',
  rolId: null as number | null,
  puestoId: null as number | null,
  tarifaHora: 2500 as number | null,
  telefono: '',
  empleadoId: null as number | null,
})

const estadoOptions = [
  { label: 'Todos', value: TODOS },
  { label: 'Activo', value: 'Activo' },
  { label: 'Inactivo', value: 'Inactivo' },
  { label: 'Bloqueado', value: 'Bloqueado' },
]

const rolFilterOptions = computed(() => [
  { label: 'Todos', value: TODOS },
  ...roles.value.map((r) => ({ label: r.nombre, value: r.nombre })),
  { label: 'Proveedor', value: ROL_PROVEEDOR },
])
const filtroProveedor = computed(() => filters.rol === ROL_PROVEEDOR)

const fichasSinUsuario = computed(() => empleados.value.filter((e) => e.usuarioId == null))
const mostrarFichasSinCuenta = computed(
  () => fichasSinUsuario.value.length > 0 || route.query.fichas === 'sin-cuenta',
)

const dialogTitle = computed(() => 'Nuevo usuario')
const altaCategoriaOptions = computed(() => [
  ...roles.value.map((r) => ({ label: r.nombre, value: r.id as number | typeof ROL_PROVEEDOR })),
  { label: 'Proveedor', value: ROL_PROVEEDOR },
])
const esAltaProveedor = computed(() => categoriaAlta.value === ROL_PROVEEDOR)
const rolSeleccionado = computed(() => roles.value.find((r) => r.id === form.rolId) ?? null)
const esRolEmpleado = computed(() => rolSeleccionado.value?.nombre === 'Empleado')
const necesitaFicha = computed(() => esRolEmpleado.value)
const fichasOpciones = computed(() => [
  { id: null as number | null, nombre: 'Crear ficha nueva' },
  ...fichasSinUsuario.value.map((e) => ({
    id: e.id as number | null,
    nombre: `${e.nombre}${e.puesto ? ` · ${e.puesto}` : ''}`,
  })),
])
const confirmTitle = computed(() =>
  pendingEstado.value?.estado === 'Inactivo' ? 'Desactivar usuario' : 'Activar usuario',
)
const confirmMessage = computed(() => {
  if (!pendingEstado.value) return ''
  const nombre = pendingEstado.value.fila.nombre
  if (pendingEstado.value.fila.tipo === 'proveedor') {
    return pendingEstado.value.estado === 'Inactivo'
      ? `¿Querés desactivar a ${nombre}? El habitual de los ítems se conserva y se marca como inactivo.`
      : `¿Querés activar a ${nombre}? Va a poder volver a elegirse como proveedor habitual.`
  }
  return pendingEstado.value.estado === 'Inactivo'
    ? `¿Querés desactivar a ${nombre}? No va a poder iniciar sesión hasta que lo vuelvas a activar.`
    : `¿Querés activar a ${nombre}? Va a poder volver a iniciar sesión.`
})
const confirmActionLabel = computed(() =>
  pendingEstado.value?.estado === 'Inactivo' ? 'Desactivar' : 'Activar',
)
const resumenTitle = computed(() =>
  resumenUsuario.value ? `Resumen de ${resumenUsuario.value.nombre}` : 'Resumen',
)
const mostrarPedidos = computed(() => {
  const r = resumen.value
  if (!r) return false
  return r.rolNombre === 'Cliente' || r.rolNombre === 'Empleado' || r.rolNombre === 'Admin' || r.pedidos.total > 0
})
const mostrarReservas = computed(() => {
  const r = resumen.value
  if (!r) return false
  return r.rolNombre === 'Cliente' || r.rolNombre === 'Empleado' || r.rolNombre === 'Admin' || r.reservas.total > 0
})
const mostrarFichajes = computed(() => {
  const r = resumen.value
  if (!r) return false
  return r.rolNombre === 'Empleado' || r.fichajes.total > 0
})
const mostrarLiquidacionesRecibidas = computed(() => {
  const r = resumen.value
  if (!r) return false
  return r.rolNombre === 'Empleado' || r.liquidacionesRecibidas.total > 0
})
const mostrarMovimientos = computed(() => {
  const r = resumen.value
  if (!r) return false
  return r.rolNombre === 'Admin' || r.movimientosStock.total > 0
})
const mostrarLiquidacionesGeneradas = computed(() => {
  const r = resumen.value
  if (!r) return false
  return r.rolNombre === 'Admin' || r.liquidacionesGeneradas.total > 0
})
const mostrarHistoria = computed(() => {
  const r = resumen.value
  if (!r) return false
  return r.rolNombre === 'Admin' || r.historia.esUltimoEditor
})
const sinActividad = computed(() => {
  const r = resumen.value
  if (!r) return false
  const hayFicha = r.cliente != null || r.empleado != null
  const hayActividad =
    r.pedidos.total > 0 ||
    r.reservas.total > 0 ||
    r.fichajes.total > 0 ||
    r.liquidacionesRecibidas.total > 0 ||
    r.movimientosStock.total > 0 ||
    r.liquidacionesGeneradas.total > 0 ||
    r.historia.esUltimoEditor
  return !hayFicha && !hayActividad
})

let searchTimer: ReturnType<typeof setTimeout> | null = null
let fichasSearchTimer: ReturnType<typeof setTimeout> | null = null
let skipFilterWatch = false

function estadoSeverity(estado: string) {
  if (estado === 'Activo') return 'success'
  if (estado === 'Inactivo') return 'danger'
  return 'warn'
}

function formatAcceso(value: string | null) {
  return formatFechaHora(value)
}

function formatFechaCivil(value: string) {
  if (!value) return '—'
  const [y, m, d] = value.slice(0, 10).split('-').map(Number)
  if (!y || !m || !d) return value
  return new Date(y, m - 1, d).toLocaleDateString('es-AR')
}

function formatHora(value: string) {
  if (!value) return '—'
  return value.length >= 5 ? value.slice(0, 5) : value
}

function formatMoney(n: number) {
  return Number(n).toLocaleString('es-AR', { style: 'currency', currency: 'ARS' })
}

function formatHours(n: number | null | undefined) {
  if (n == null) return '—'
  return Number(n).toLocaleString('es-AR', { maximumFractionDigits: 4 })
}

function apiMessage(e: unknown, fallback: string) {
  const data = (e as { response?: { data?: { message?: string; errors?: { errorMessage?: string }[] } } })
    ?.response?.data
  return data?.errors?.[0]?.errorMessage ?? data?.message ?? fallback
}

function filtroActivo(value: string) {
  const normalized = value.trim()
  if (!normalized || normalized.toLowerCase() === TODOS) return undefined
  return normalized
}

async function telefonosPlataforma(excludeProveedorId?: number) {
  const [{ data: fichas }, { data: catalogo }, { data: personal }] = await Promise.all([
    clienteService.list(),
    proveedorService.list(),
    empleadoService.list(),
  ])
  return [
    ...fichas.map((c) => c.telefono),
    ...catalogo.filter((p) => p.id !== excludeProveedorId).map((p) => p.telefono),
    ...personal.map((e) => e.telefono),
  ]
}

async function emailProveedorDisponible(email: string, excludeProveedorId?: number) {
  const clave = emailNormalizado(email)
  if (!clave) return true
  const [{ data: cuentas }, { data: catalogo }] = await Promise.all([
    usuarioService.list(),
    proveedorService.list(),
  ])
  const ocupados = [
    ...cuentas.map((u) => u.email),
    ...catalogo.filter((p) => p.id !== excludeProveedorId).map((p) => p.email),
  ]
  return !emailOcupado(email, ocupados)
}

async function emailCuentaDisponible(email: string, excludeUsuarioId?: number) {
  const [{ data: cuentas }, { data: catalogo }] = await Promise.all([
    usuarioService.list(),
    proveedorService.list(),
  ])
  const ocupados = [
    ...cuentas.filter((u) => u.id !== excludeUsuarioId).map((u) => u.email),
    ...catalogo.map((p) => p.email),
  ]
  return !emailOcupado(email, ocupados)
}

function mensajeNombreInvalido(nombre: string) {
  const trimmed = nombre.trim()
  if (/\d/.test(trimmed)) return 'El nombre no puede incluir números.'
  const letras = [...trimmed].filter((c) => /\p{L}/u.test(c)).length
  if (letras < 4) return 'El nombre debe tener al menos 4 letras.'
  if (!/^[\p{L}]+(?:\s+[\p{L}]+)*$/u.test(trimmed)) return 'El nombre solo puede tener letras.'
  return null
}

function mensajeNombreProveedor(nombre: string) {
  const trimmed = nombre.trim()
  if (!trimmed) return 'El nombre es obligatorio.'
  if (trimmed.length > 100) return 'El nombre admite hasta 100 caracteres.'
  return null
}

function fichaDeUsuario(u: Usuario) {
  return empleados.value.find((e) => e.usuarioId === u.id) ?? null
}

function filaDesdeUsuario(u: Usuario): FilaListado {
  return {
    clave: `u-${u.id}`,
    tipo: 'usuario',
    id: u.id,
    nombre: u.nombre,
    email: u.email,
    rolNombre: u.rolNombre,
    estado: u.estado,
    clienteId: u.clienteId ?? null,
    visitas: u.visitas ?? null,
    usuario: u,
  }
}

function filaDesdeProveedor(p: Proveedor): FilaListado {
  return {
    clave: `p-${p.id}`,
    tipo: 'proveedor',
    id: p.id,
    nombre: p.nombre,
    email: p.email ?? '',
    rolNombre: ROL_PROVEEDOR,
    estado: p.activo ? 'Activo' : 'Inactivo',
    clienteId: null,
    visitas: null,
    proveedor: p,
  }
}

function estadoProveedorFiltro() {
  if (filters.estado === 'Activo') return true
  if (filters.estado === 'Inactivo') return false
  return undefined
}

function resetFilters() {
  skipFilterWatch = true
  filters.q = ''
  filters.rol = TODOS
  filters.estado = TODOS
  skipFilterWatch = false
}

async function quitarQuerySeccion() {
  if (route.query.seccion !== 'proveedores' && route.query.seccion !== 'clientes') return
  const query = { ...route.query }
  delete query.seccion
  await router.replace({ query })
}

async function limpiarFiltros() {
  if (searchTimer) {
    clearTimeout(searchTimer)
    searchTimer = null
  }
  resetFilters()
  await quitarQuerySeccion()
  await load()
}

async function loadRoles() {
  const { data } = await usuarioService.listRoles()
  roles.value = data
}

async function loadPuestos() {
  const { data } = await empleadoService.listPuestos()
  puestos.value = data
}

async function loadEmpleados() {
  const { data } = await empleadoService.list()
  empleados.value = data
}

async function loadFichasSinCuenta() {
  if (!isAdmin.value) return
  fichasLoading.value = true
  try {
    const { data } = await empleadoService.list({
      q: fichasFilters.q.trim() || undefined,
      activo: fichasFilters.soloActivos ? true : undefined,
    })
    fichasSinCuenta.value = data.filter((e) => e.usuarioId == null)
  } catch (e: unknown) {
    error.value = apiMessage(e, 'No se pudieron cargar las fichas sin cuenta.')
  } finally {
    fichasLoading.value = false
  }
}

function resetFichaForm() {
  form.puestoId = puestos.value[0]?.id ?? null
  form.tarifaHora = 2500
  form.telefono = ''
  form.empleadoId = null
}

function resetProveedorForm() {
  Object.assign(proveedorForm, {
    nombre: '',
    contacto: '',
    telefono: '',
    email: '',
    notas: '',
    activo: true,
  })
}

async function load() {
  if (!isAdmin.value) return
  loading.value = true
  error.value = null
  try {
    const q = filters.q.trim() || undefined
    const incluirUsuarios = filters.rol !== ROL_PROVEEDOR
    const incluirProveedores =
      (filters.rol === TODOS || filters.rol === ROL_PROVEEDOR) && filters.estado !== 'Bloqueado'

    const usuariosPromise = incluirUsuarios
      ? usuarioService.list({
          q,
          rol: filtroActivo(filters.rol),
          estado: filtroActivo(filters.estado),
        })
      : Promise.resolve({ data: [] as Usuario[] })

    const proveedoresPromise = incluirProveedores
      ? proveedorService.list({
          q,
          activo: estadoProveedorFiltro(),
        })
      : Promise.resolve({ data: [] as Proveedor[] })

    const [usuariosRes, proveedoresRes] = await Promise.all([usuariosPromise, proveedoresPromise])
    usuarios.value = usuariosRes.data
    proveedores.value = proveedoresRes.data
    filas.value = [
      ...usuarios.value.map(filaDesdeUsuario),
      ...proveedores.value.map(filaDesdeProveedor),
    ].sort((a, b) => a.nombre.localeCompare(b.nombre, 'es', { sensitivity: 'base' }))
  } catch (e: unknown) {
    error.value = apiMessage(e, 'No se pudo cargar el listado.')
  } finally {
    loading.value = false
  }
}

function scheduleSearch() {
  if (skipFilterWatch) return
  if (searchTimer) clearTimeout(searchTimer)
  searchTimer = setTimeout(() => {
    void load()
  }, 300)
}

function scheduleFichasSearch() {
  if (fichasSearchTimer) clearTimeout(fichasSearchTimer)
  fichasSearchTimer = setTimeout(() => {
    void loadFichasSinCuenta()
  }, 300)
}

async function ensureCatalogos() {
  const jobs: Promise<void>[] = []
  if (roles.value.length === 0) jobs.push(loadRoles())
  if (puestos.value.length === 0) jobs.push(loadPuestos())
  if (jobs.length === 0) return
  await Promise.all(jobs)
}

async function refreshFichas() {
  await Promise.all([loadEmpleados(), loadFichasSinCuenta()])
}

async function openCreate() {
  form.nombre = ''
  form.email = ''
  form.password = ''
  resetProveedorForm()
  dialogError.value = null
  try {
    await ensureCatalogos()
  } catch (e: unknown) {
    dialogError.value = apiMessage(e, 'No se pudieron cargar roles o puestos.')
  }
  if (filtroProveedor.value) {
    categoriaAlta.value = ROL_PROVEEDOR
    form.rolId = null
  } else {
    form.rolId = roles.value[0]?.id ?? null
    categoriaAlta.value = form.rolId
  }
  resetFichaForm()
  dialogVisible.value = true
  void loadEmpleados()
}

async function openFichaFila(fila: FilaListado) {
  error.value = null
  if (fila.tipo === 'proveedor' && fila.proveedor) {
    fichaProveedor.value = fila.proveedor
    fichaProveedorVisible.value = true
    return
  }
  if (fila.usuario) await openFichaDesdeUsuario(fila.usuario)
}

async function openFichaDesdeUsuario(u: Usuario) {
  error.value = null
  try {
    await ensureCatalogos()
    await loadEmpleados()
  } catch (e: unknown) {
    error.value = apiMessage(e, 'No se pudieron cargar roles, puestos o fichas.')
    return
  }
  const ficha = fichaDeUsuario(u)
  if (u.rolNombre === 'Empleado' && !ficha) {
    error.value = `El usuario "${u.nombre}" tiene rol Empleado y no tiene ficha vinculada.`
    return
  }
  fichaUsuario.value = u
  fichaEmpleado.value = ficha
  fichaCuentaVisible.value = true
}

function openFichaSinCuenta(e: Empleado) {
  fichaUsuario.value = null
  fichaEmpleado.value = e
  fichaVisible.value = true
}

async function onFichaChanged() {
  try {
    await refreshFichas()
    if (fichaEmpleado.value) {
      const actualizado = empleados.value.find((e) => e.id === fichaEmpleado.value!.id)
      if (actualizado) fichaEmpleado.value = actualizado
    }
  } catch (e: unknown) {
    error.value = apiMessage(e, 'No se pudieron actualizar las fichas.')
  }
}

async function onCuentaSaved(actualizado: Usuario) {
  try {
    await load()
    await refreshFichas()
    let fresco = usuarios.value.find((u) => u.id === actualizado.id) ?? actualizado
    try {
      const { data } = await usuarioService.getById(actualizado.id)
      fresco = data
    } catch {
      /* el listado o la respuesta del PUT alcanzan para refrescar la Ficha */
    }
    fichaUsuario.value = fresco
    fichaEmpleado.value = fichaDeUsuario(fresco)
    if (fresco.rolNombre === 'Empleado' && !fichaEmpleado.value) {
      error.value = `El usuario "${fresco.nombre}" tiene rol Empleado y no tiene ficha vinculada.`
    }
  } catch (e: unknown) {
    error.value = apiMessage(e, 'No se pudo actualizar la ficha.')
  }
}

async function onProveedorSaved(actualizado: Proveedor) {
  fichaProveedor.value = actualizado
  try {
    await load()
    const fresco = proveedores.value.find((p) => p.id === actualizado.id)
    if (fresco) fichaProveedor.value = fresco
  } catch (e: unknown) {
    error.value = apiMessage(e, 'No se pudo actualizar el listado.')
  }
}

async function openResumen(u: Usuario) {
  if (!isAdmin.value) return
  resumenUsuario.value = u
  resumen.value = null
  resumenError.value = null
  resumenVisible.value = true
  resumenLoading.value = true
  try {
    const { data } = await usuarioService.getResumen(u.id)
    resumen.value = data
  } catch (e: unknown) {
    resumenError.value = apiMessage(e, 'No se pudo cargar el resumen.')
  } finally {
    resumenLoading.value = false
  }
}

function cerrarResumen() {
  resumenVisible.value = false
  resumen.value = null
  resumenError.value = null
  resumenUsuario.value = null
}

async function save() {
  if (!isAdmin.value) return
  if (esAltaProveedor.value) {
    await saveProveedor()
    return
  }
  if (form.rolId == null) return
  dialogError.value = null
  success.value = null
  const nombreError = mensajeNombreInvalido(form.nombre)
  if (nombreError) {
    dialogError.value = nombreError
    return
  }
  if (necesitaFicha.value) {
    if (form.puestoId == null) {
      dialogError.value = 'El puesto es obligatorio.'
      return
    }
    if (form.tarifaHora == null || Number(form.tarifaHora) <= 0) {
      dialogError.value = 'La tarifa por hora debe ser mayor a 0.'
      return
    }
  }
  saving.value = true
  try {
    const emailLibre = await emailCuentaDisponible(form.email)
    if (!emailLibre) {
      dialogError.value = 'Ese email ya está cargado en el sistema.'
      saving.value = false
      return
    }
  } catch {
    // La API sigue siendo la fuente de verdad si no se puede consultar el listado.
  }
  const payload: UsuarioPayload = {
    nombre: form.nombre.trim(),
    email: form.email.trim(),
    rolId: form.rolId,
    password: form.password,
  }
  if (necesitaFicha.value) {
    payload.puestoId = form.puestoId
    payload.tarifaHora = Number(form.tarifaHora)
    payload.telefono = form.telefono.trim() || null
    payload.empleadoId = form.empleadoId
  }
  try {
    await usuarioService.create(payload)
    success.value = 'Usuario creado.'
    dialogVisible.value = false
    resetFilters()
    await load()
    await refreshFichas()
  } catch (e: unknown) {
    dialogError.value = apiMessage(e, 'No se pudo guardar el usuario.')
    await nextTick()
    document.querySelector('.p-dialog .p-message')?.scrollIntoView({ block: 'nearest' })
  } finally {
    saving.value = false
  }
}

function pedirCambioEstado(fila: FilaListado, estado: 'Activo' | 'Inactivo') {
  if (!isAdmin.value) return
  pendingEstado.value = { fila, estado }
  confirmVisible.value = true
}

function payloadProveedor() {
  return {
    nombre: proveedorForm.nombre.trim(),
    contacto: proveedorForm.contacto.trim() || null,
    telefono: proveedorForm.telefono.trim() || null,
    email: proveedorForm.email.trim() || null,
    notas: proveedorForm.notas.trim() || null,
    activo: proveedorForm.activo,
  }
}

async function saveProveedor() {
  if (!isAdmin.value) return
  dialogError.value = null
  success.value = null
  const nombreError = mensajeNombreProveedor(proveedorForm.nombre)
  if (nombreError) {
    dialogError.value = nombreError
    return
  }
  saving.value = true
  try {
    const nombre = proveedorForm.nombre.trim()
    const { data: existentes } = await proveedorService.list()
    const duplicado = existentes.some(
      (p) => p.nombre.trim().toLowerCase() === nombre.toLowerCase(),
    )
    if (duplicado) {
      dialogError.value = 'Ya existe un proveedor con ese nombre.'
      return
    }
    const email = proveedorForm.email.trim()
    if (email && !(await emailProveedorDisponible(email))) {
      dialogError.value = 'Ese email ya está cargado en el sistema.'
      return
    }
    const telefono = proveedorForm.telefono.trim()
    if (telefonoClave(telefono)) {
      const ocupados = await telefonosPlataforma()
      if (telefonoOcupado(telefono, ocupados)) {
        dialogError.value = 'Ese teléfono ya está registrado en la plataforma.'
        return
      }
    }
    await proveedorService.create(payloadProveedor())
    success.value = 'Proveedor creado.'
    dialogVisible.value = false
    await load()
  } catch (e: unknown) {
    dialogError.value = apiMessage(e, 'No se pudo guardar el proveedor.')
    await nextTick()
    document.querySelector('.p-dialog .p-message')?.scrollIntoView({ block: 'nearest' })
  } finally {
    saving.value = false
  }
}

function cancelarCambioEstado() {
  confirmVisible.value = false
  pendingEstado.value = null
}

async function confirmarCambioEstado() {
  if (!isAdmin.value || !pendingEstado.value) return
  const { fila, estado } = pendingEstado.value
  confirmVisible.value = false
  error.value = null
  success.value = null
  try {
    if (fila.tipo === 'proveedor' && fila.proveedor) {
      const p = fila.proveedor
      await proveedorService.update(p.id, {
        nombre: p.nombre,
        contacto: p.contacto ?? null,
        telefono: p.telefono ?? null,
        email: p.email ?? null,
        notas: p.notas ?? null,
        activo: estado === 'Activo',
      })
      success.value =
        estado === 'Inactivo' ? `Proveedor "${p.nombre}" desactivado.` : `Proveedor "${p.nombre}" activado.`
    } else if (fila.usuario) {
      await usuarioService.cambiarEstado(fila.usuario.id, { estado })
      success.value =
        estado === 'Inactivo'
          ? `Usuario "${fila.nombre}" desactivado.`
          : `Usuario "${fila.nombre}" activado.`
    }
    await load()
  } catch (e: unknown) {
    error.value = apiMessage(e, 'No se pudo cambiar el estado.')
  }
}

async function enfocarFichasSinCuenta() {
  if (route.query.fichas !== 'sin-cuenta') return
  await nextTick()
  fichasSection.value?.scrollIntoView({ behavior: 'smooth', block: 'start' })
}

function aplicarFiltroSeccionDesdeQuery() {
  if (route.query.seccion === 'proveedores') {
    skipFilterWatch = true
    filters.rol = ROL_PROVEEDOR
    skipFilterWatch = false
    return
  }
  if (route.query.seccion === 'clientes') {
    skipFilterWatch = true
    filters.rol = ROL_CLIENTE
    skipFilterWatch = false
  }
}

async function openHistorial(fila: FilaListado) {
  if (fila.tipo !== 'usuario' || fila.clienteId == null) return
  historialNombre.value = fila.nombre
  historialVisible.value = true
  historialLoading.value = true
  historialItems.value = []
  error.value = null
  try {
    const { data } = await clienteService.historial(fila.clienteId)
    historialItems.value = data
  } catch (e: unknown) {
    error.value = apiMessage(e, 'No se pudo cargar el historial.')
    historialVisible.value = false
  } finally {
    historialLoading.value = false
  }
}

watch(
  () => filters.q,
  () => {
    scheduleSearch()
  },
)

watch(
  () => [filters.rol, filters.estado] as const,
  () => {
    if (skipFilterWatch) return
    if (filters.rol !== ROL_PROVEEDOR && route.query.seccion === 'proveedores') void quitarQuerySeccion()
    if (filters.rol !== ROL_CLIENTE && route.query.seccion === 'clientes') void quitarQuerySeccion()
    void load()
  },
)

watch(
  () => fichasFilters.q,
  () => {
    scheduleFichasSearch()
  },
)

watch(
  () => fichasFilters.soloActivos,
  () => {
    void loadFichasSinCuenta()
  },
)

watch(categoriaAlta, (value) => {
  form.rolId = typeof value === 'number' ? value : null
})

watch(
  () => route.query.fichas,
  () => {
    void enfocarFichasSinCuenta()
  },
)

watch(
  () => route.query.seccion,
  () => {
    aplicarFiltroSeccionDesdeQuery()
    void load()
  },
)

onMounted(async () => {
  if (!isAdmin.value) return
  aplicarFiltroSeccionDesdeQuery()
  const catalogos = Promise.allSettled([loadRoles(), loadPuestos(), loadEmpleados(), loadFichasSinCuenta()])
  await load()
  const resultados = await catalogos
  if (!error.value && resultados.some((r) => r.status === 'rejected')) {
    error.value = 'No se pudieron cargar roles, puestos o fichas. El listado igual está disponible.'
  }
  await enfocarFichasSinCuenta()
})

onUnmounted(() => {
  if (searchTimer) clearTimeout(searchTimer)
  if (fichasSearchTimer) clearTimeout(fichasSearchTimer)
})
</script>

<template>
  <div class="menu-page">
    <EncabezadoPagina titulo="Usuarios">
      <template #descripcion>
        <p>Cuentas, personal, proveedores, horas y liquidaciones</p>
      </template>
      <RouterLink to="/dashboard" class="back-link">← Menú principal</RouterLink>
      <Button
        v-if="isAdmin"
        label="Nuevo usuario"
        icon="pi pi-plus"
        @click="openCreate"
      />
    </EncabezadoPagina>

    <Message v-if="error" severity="error" :closable="true" @close="error = null">{{ error }}</Message>
    <Message v-if="success" severity="success" :closable="true" @close="success = null">{{ success }}</Message>

    <section v-if="isAdmin" class="filters">
      <div class="filter-field">
        <label for="q">Buscar</label>
        <InputText id="q" v-model="filters.q" placeholder="Nombre o email" class="w-full" />
      </div>
      <div class="filter-field">
        <label for="rol">Rol</label>
        <Select
          id="rol"
          v-model="filters.rol"
          :options="rolFilterOptions"
          option-label="label"
          option-value="value"
          placeholder="Todos"
          class="w-full"
        />
      </div>
      <div class="filter-field">
        <label for="estado">Estado</label>
        <Select
          id="estado"
          v-model="filters.estado"
          :options="estadoOptions"
          option-label="label"
          option-value="value"
          placeholder="Todos"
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
      :value="filas"
      :loading="loading"
      data-key="clave"
    >
      <Column field="nombre" header="Nombre" />
      <Column header="Email">
        <template #body="{ data }">{{ data.email || '—' }}</template>
      </Column>
      <Column field="rolNombre" header="Rol" />
      <Column header="Estado">
        <template #body="{ data }">
          <Tag :value="data.estado" :severity="estadoSeverity(data.estado)" />
        </template>
      </Column>
      <Column header="Acciones" style="width: 14rem">
        <template #body="{ data }">
          <div class="row-actions">
            <Button
              icon="pi pi-id-card"
              text
              rounded
              aria-label="Ficha"
              @click="openFichaFila(data)"
            />
            <Button
              v-if="data.tipo === 'usuario' && data.clienteId != null"
              icon="pi pi-history"
              text
              rounded
              aria-label="Historial"
              @click="openHistorial(data)"
            />
            <Button
              v-if="data.estado === 'Activo'"
              icon="pi pi-ban"
              text
              rounded
              severity="danger"
              aria-label="Desactivar"
              :disabled="data.tipo === 'usuario' && data.id === auth.usuario?.id"
              @click="pedirCambioEstado(data, 'Inactivo')"
            />
            <Button
              v-else-if="data.estado !== 'Bloqueado'"
              icon="pi pi-check"
              text
              rounded
              severity="success"
              aria-label="Activar"
              @click="pedirCambioEstado(data, 'Activo')"
            />
          </div>
        </template>
      </Column>
      <template #empty>
        {{ loading ? 'Cargando…' : 'No hay registros para mostrar.' }}
      </template>
    </TablaListado>

    <section
      v-if="isAdmin && mostrarFichasSinCuenta"
      id="fichas-sin-cuenta"
      ref="fichasSection"
      class="fichas-sin-cuenta"
    >
      <header class="fichas-header">
        <h2>Fichas sin cuenta</h2>
        <p>Personal sin usuario vinculado. La ficha se edita acá; el alta sigue en el alta o promoción a Empleado.</p>
      </header>

      <section class="filters">
        <div class="filter-field">
          <label for="fichasQ">Buscar</label>
          <InputText
            id="fichasQ"
            v-model="fichasFilters.q"
            placeholder="Nombre, puesto o teléfono"
            class="w-full"
          />
        </div>
        <div class="filter-field check">
          <label for="fichasSoloActivos">Solo activos</label>
          <Checkbox id="fichasSoloActivos" v-model="fichasFilters.soloActivos" binary />
        </div>
        <LeyendaAcciones :items="leyendaFichas" />
      </section>

      <TablaListado
        :value="fichasSinCuenta"
        :loading="fichasLoading"
        data-key="id"
      >
        <Column field="nombre" header="Nombre" />
        <Column header="Puesto">
          <template #body="{ data }">{{ data.puesto || '—' }}</template>
        </Column>
        <Column header="Tarifa">
          <template #body="{ data }">{{ formatMoney(data.tarifaHora) }}</template>
        </Column>
        <Column header="Horas">
          <template #body="{ data }">{{ formatHours(data.horasTrabajadas) }}</template>
        </Column>
        <Column header="Estado">
          <template #body="{ data }">
            <Tag :value="data.activo ? 'Activo' : 'Inactivo'" :severity="data.activo ? 'success' : 'danger'" />
          </template>
        </Column>
        <Column header="Acciones" style="width: 8rem">
          <template #body="{ data }">
            <div class="row-actions">
              <Button
                icon="pi pi-id-card"
                text
                rounded
                aria-label="Ficha"
                @click="openFichaSinCuenta(data)"
              />
            </div>
          </template>
        </Column>
        <template #empty>
          {{ fichasLoading ? 'Cargando fichas…' : 'No hay fichas sin cuenta para mostrar.' }}
        </template>
      </TablaListado>
    </section>

    <Message v-if="!isAdmin" severity="warn">Solo el administrador gestiona usuarios.</Message>

    <FichaCuentaDialog
      v-model:visible="fichaCuentaVisible"
      :usuario="fichaUsuario"
      :empleado="fichaEmpleado"
      :roles="roles"
      :puestos="puestos"
      :fichas-sin-usuario="fichasSinUsuario"
      @saved="onCuentaSaved"
      @ficha-saved="onFichaChanged"
      @ficha-changed="onFichaChanged"
      @resumen="openResumen"
    />

    <FichaProveedorDialog
      v-model:visible="fichaProveedorVisible"
      :proveedor="fichaProveedor"
      @saved="onProveedorSaved"
    />

    <FichaEmpleadoDialog
      v-if="fichaVisible"
      v-model:visible="fichaVisible"
      :empleado="fichaEmpleado"
      :usuario="fichaUsuario"
      :puestos="puestos"
      @saved="onFichaChanged"
      @changed="onFichaChanged"
    />

    <Dialog
      v-model:visible="resumenVisible"
      :header="resumenTitle"
      modal
      :style="{ width: 'min(640px, 95vw)' }"
      @hide="cerrarResumen"
    >
      <div class="resumen-dialog">
        <p v-if="resumenLoading" class="resumen-loading">Cargando resumen…</p>
        <Message v-if="resumenError" severity="error" :closable="true" @close="resumenError = null">
          {{ resumenError }}
        </Message>
        <template v-if="resumen && !resumenLoading">
          <p class="resumen-subtitle">
            <span>{{ resumen.email }}</span>
            <span>·</span>
            <Tag :value="resumen.rolNombre" />
            <Tag :value="resumen.estado" :severity="estadoSeverity(resumen.estado)" />
            <span>· {{ formatAcceso(resumen.ultimoAcceso) }}</span>
          </p>

          <p v-if="resumen.cliente" class="resumen-ficha">
            Ficha de cliente · visitas: {{ resumen.cliente.visitas }}
            · {{ resumen.cliente.activo ? 'activa' : 'inactiva' }}
          </p>
          <p v-if="resumen.empleado" class="resumen-ficha">
            Ficha de empleado · {{ resumen.empleado.puestoNombre || 'sin puesto' }}
            · {{ resumen.empleado.horasTrabajadas }} h
            · {{ formatMoney(resumen.empleado.tarifaHora) }}/h
            · fichaje abierto: {{ resumen.empleado.tieneFichajeAbierto ? 'sí' : 'no' }}
          </p>

          <p v-if="sinActividad" class="resumen-empty">Esta cuenta todavía no tiene actividad registrada.</p>

          <div v-else class="resumen-cards">
            <article v-if="mostrarPedidos" class="resumen-card">
              <h3>Pedidos</h3>
              <p>{{ resumen.pedidos.total }}</p>
              <small>
                {{ resumen.pedidos.enPreparacion }} en prep. · {{ resumen.pedidos.listo }} listos ·
                {{ resumen.pedidos.entregado }} entregados · {{ resumen.pedidos.cobrado }} cobrados ·
                {{ resumen.pedidos.cancelado }} cancelados
              </small>
              <small>{{ formatMoney(resumen.pedidos.sumaTotalPedidos) }}</small>
            </article>
            <article v-if="mostrarReservas" class="resumen-card">
              <h3>Reservas</h3>
              <p>{{ resumen.reservas.total }}</p>
              <small>
                {{ resumen.reservas.confirmada }} confirmadas · {{ resumen.reservas.cancelada }} canceladas ·
                {{ resumen.reservas.finalizada }} finalizadas
              </small>
            </article>
            <article v-if="mostrarFichajes" class="resumen-card">
              <h3>Fichajes</h3>
              <p>{{ resumen.fichajes.total }}</p>
              <small>
                {{ resumen.fichajes.cerrados }} cerrados · {{ resumen.fichajes.abiertos }} abiertos ·
                {{ resumen.fichajes.horasCerradas }} h
              </small>
            </article>
            <article v-if="mostrarLiquidacionesRecibidas" class="resumen-card">
              <h3>Liquidaciones recibidas</h3>
              <p>{{ resumen.liquidacionesRecibidas.total }}</p>
              <small>{{ formatMoney(resumen.liquidacionesRecibidas.montoTotal) }}</small>
            </article>
            <article v-if="mostrarMovimientos" class="resumen-card">
              <h3>Movimientos de stock</h3>
              <p>{{ resumen.movimientosStock.total }}</p>
              <small>
                {{ resumen.movimientosStock.entradas }} entradas · {{ resumen.movimientosStock.salidas }} salidas
              </small>
            </article>
            <article v-if="mostrarLiquidacionesGeneradas" class="resumen-card">
              <h3>Liquidaciones generadas</h3>
              <p>{{ resumen.liquidacionesGeneradas.total }}</p>
              <small>{{ formatMoney(resumen.liquidacionesGeneradas.montoTotal) }}</small>
            </article>
            <article v-if="mostrarHistoria" class="resumen-card">
              <h3>Historia</h3>
              <p>{{ resumen.historia.esUltimoEditor ? 'Último editor' : 'No es el último editor' }}</p>
              <small v-if="resumen.historia.actualizadoUtc">{{ formatFechaHora(resumen.historia.actualizadoUtc) }}</small>
            </article>
          </div>

          <p v-if="resumen.pedidos.total > 0" class="resumen-note">
            Los importes son el total de pedidos creados por esta cuenta. Los cobros no se atribuyen a un usuario.
          </p>

          <section v-if="resumen.pedidos.recientes.length" class="resumen-block">
            <h3>Pedidos recientes</h3>
            <ul class="resumen-list">
              <li v-for="p in resumen.pedidos.recientes" :key="p.id">
                {{ p.tipo }} · {{ p.estado }} · {{ formatMoney(p.total) }} ·
                {{ formatFechaHora(p.fechaCreacion) }}
              </li>
            </ul>
          </section>
          <section v-if="resumen.reservas.recientes.length" class="resumen-block">
            <h3>Reservas recientes</h3>
            <ul class="resumen-list">
              <li v-for="r in resumen.reservas.recientes" :key="r.id">
                {{ formatFechaCivil(r.fecha) }} {{ formatHora(r.horaInicio) }} ·
                {{ r.ambienteNombre }} · {{ r.estado }} · {{ r.personas }} pers. · {{ r.clienteNombre }}
              </li>
            </ul>
          </section>
          <section v-if="resumen.fichajes.recientes.length" class="resumen-block">
            <h3>Fichajes recientes</h3>
            <ul class="resumen-list">
              <li v-for="f in resumen.fichajes.recientes" :key="f.id">
                {{ formatFechaHora(f.entradaUtc) }} →
                {{ f.salidaUtc ? formatFechaHora(f.salidaUtc) : 'abierto' }}
                <template v-if="f.horas != null"> · {{ f.horas }} h</template>
              </li>
            </ul>
          </section>
          <section v-if="resumen.liquidacionesRecibidas.recientes.length" class="resumen-block">
            <h3>Liquidaciones recibidas</h3>
            <ul class="resumen-list">
              <li v-for="l in resumen.liquidacionesRecibidas.recientes" :key="l.id">
                {{ formatFechaCivil(l.periodoDesde) }} – {{ formatFechaCivil(l.periodoHasta) }} ·
                {{ l.horas }} h · {{ formatMoney(l.monto) }} · {{ formatFechaHora(l.generadaEnUtc) }}
              </li>
            </ul>
          </section>
          <section v-if="resumen.movimientosStock.recientes.length" class="resumen-block">
            <h3>Movimientos recientes</h3>
            <ul class="resumen-list">
              <li v-for="m in resumen.movimientosStock.recientes" :key="m.id">
                {{ m.stockItemNombre }} · {{ m.tipo }} · {{ m.cantidad }} · {{ formatFechaHora(m.fechaUtc) }}
              </li>
            </ul>
          </section>
          <section v-if="resumen.liquidacionesGeneradas.recientes.length" class="resumen-block">
            <h3>Liquidaciones generadas</h3>
            <ul class="resumen-list">
              <li v-for="l in resumen.liquidacionesGeneradas.recientes" :key="l.id">
                {{ l.empleadoNombre }} · {{ formatFechaCivil(l.periodoDesde) }} –
                {{ formatFechaCivil(l.periodoHasta) }} · {{ formatMoney(l.monto) }} ·
                {{ formatFechaHora(l.generadaEnUtc) }}
              </li>
            </ul>
          </section>
        </template>
        <div class="form-actions ficha-emp-actions">
          <Button type="button" label="Cerrar" severity="secondary" class="btn-cancelar" @click="cerrarResumen" />
        </div>
      </div>
    </Dialog>

    <Dialog
      v-model:visible="dialogVisible"
      :header="dialogTitle"
      modal
      :style="{ width: 'min(480px, 95vw)' }"
    >
      <form class="product-form" @submit.prevent="save">
        <label for="categoriaAlta">Categoría</label>
        <Select
          id="categoriaAlta"
          v-model="categoriaAlta"
          :options="altaCategoriaOptions"
          option-label="label"
          option-value="value"
          placeholder="Elegí una categoría"
          class="w-full"
        />

        <template v-if="esAltaProveedor">
          <label for="provNombre">Nombre</label>
          <InputText id="provNombre" v-model="proveedorForm.nombre" class="w-full" required maxlength="100" />
          <p class="hint">Obligatorio. Hasta 100 caracteres. Único en el catálogo.</p>

          <label for="provContacto">Contacto</label>
          <InputText id="provContacto" v-model="proveedorForm.contacto" class="w-full" maxlength="100" />

          <label for="provTelefono">Teléfono</label>
          <InputText id="provTelefono" v-model="proveedorForm.telefono" class="w-full" maxlength="30" />

          <label for="provEmail">Email (opcional)</label>
          <InputText id="provEmail" v-model="proveedorForm.email" type="email" class="w-full" maxlength="150" />

          <label for="provNotas">Notas</label>
          <Textarea id="provNotas" v-model="proveedorForm.notas" rows="2" class="w-full" auto-resize maxlength="300" />

          <div class="check-row">
            <Checkbox id="provActivoForm" v-model="proveedorForm.activo" binary />
            <label for="provActivoForm">Activo</label>
          </div>
        </template>

        <template v-else>
        <label for="nombre">Nombre</label>
        <InputText id="nombre" v-model="form.nombre" class="w-full" required maxlength="100" />
        <p class="hint">Mínimo 4 letras, sin números.</p>

        <label for="email">Email</label>
        <InputText id="email" v-model="form.email" type="email" class="w-full" required maxlength="150" />

        <label for="password">Contraseña</label>
        <InputText
          id="password"
          v-model="form.password"
          type="password"
          class="w-full"
          required
          minlength="8"
          autocomplete="new-password"
        />
        <p class="hint">Obligatoria al crear. Mínimo 8 caracteres.</p>
        <template v-if="necesitaFicha">
          <label for="puestoId">Puesto</label>
          <Select
            id="puestoId"
            v-model="form.puestoId"
            :options="puestos"
            option-label="nombre"
            option-value="id"
            placeholder="Elegí un puesto"
            class="w-full"
          />

          <label for="tarifaHora">Tarifa por hora</label>
          <InputNumber
            id="tarifaHora"
            v-model="form.tarifaHora"
            mode="currency"
            currency="ARS"
            locale="es-AR"
            class="w-full"
            :min="0.01"
          />
          <p class="hint">Obligatoria. Sugerida: 2500.</p>

          <label for="telefonoEmp">Teléfono (opcional)</label>
          <InputText id="telefonoEmp" v-model="form.telefono" class="w-full" maxlength="30" />

          <label for="empleadoId">Ficha existente (opcional)</label>
          <Select
            id="empleadoId"
            v-model="form.empleadoId"
            :options="fichasOpciones"
            option-label="nombre"
            option-value="id"
            placeholder="Crear ficha nueva"
            class="w-full"
            show-clear
          />
          <p class="hint">
            Si elegís una ficha sin usuario, se vincula y se conservan horas y fichajes.
          </p>
        </template>
        </template>

        <Message v-if="dialogError" severity="error" :closable="true" @close="dialogError = null">
          {{ dialogError }}
        </Message>

        <div class="form-actions product-form-actions">
          <Button type="button" label="Cancelar" severity="secondary" text class="btn-cancelar" @click="dialogVisible = false" />
          <Button
            type="submit"
            label="Guardar"
            :loading="saving"
            :disabled="categoriaAlta == null"
          />
        </div>
      </form>
    </Dialog>

    <Dialog
      v-model:visible="historialVisible"
      :header="historialNombre ? `Historial — ${historialNombre}` : 'Historial'"
      modal
      class="historial-dialog"
      :style="{ width: 'min(980px, 96vw)' }"
    >
      <TablaListado :value="historialItems" :loading="historialLoading" data-key="pedidoId" table-class="historial-table">
        <Column header="Fecha">
          <template #body="{ data }">
            {{ formatFechaHora(data.fechaCreacion) }}
          </template>
        </Column>
        <Column field="tipo" header="Tipo" />
        <Column field="estado" header="Estado" />
        <Column header="Subtotal">
          <template #body="{ data }">{{ formatMoney(data.subtotal) }}</template>
        </Column>
        <Column header="Total">
          <template #body="{ data }">{{ formatMoney(data.total) }}</template>
        </Column>
        <Column header="Desc.">
          <template #body="{ data }">
            {{ data.descuentoMonto > 0 ? formatMoney(data.descuentoMonto) : '—' }}
          </template>
        </Column>
        <Column header="Cobrado">
          <template #body="{ data }">{{ formatMoney(data.pagosCompletados) }}</template>
        </Column>
        <template #empty>Sin pedidos vinculados.</template>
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
      <div class="form-actions product-form-actions">
        <Button type="button" label="Cancelar" severity="secondary" text class="btn-cancelar" @click="cancelarCambioEstado" />
        <Button
          type="button"
          :label="confirmActionLabel"
          :severity="pendingEstado?.estado === 'Inactivo' ? 'danger' : 'success'"
          @click="confirmarCambioEstado"
        />
      </div>
    </Dialog>
  </div>
</template>

<style scoped>
.fichas-sin-cuenta {
  margin-top: 2rem;
}
.fichas-header h2 {
  margin: 0 0 0.25rem;
  font-size: 1.25rem;
}
.fichas-header p {
  margin: 0 0 0.5rem;
  color: #57534e;
}
</style>
