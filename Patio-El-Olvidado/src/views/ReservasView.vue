<script setup lang="ts">
import { computed, nextTick, onMounted, reactive, ref, watch } from 'vue'
import { useRoute } from 'vue-router'
import { useAuthStore } from '../stores/auth'
import { clienteService } from '../services/clienteService'
import { ambienteService } from '../services/eventoService'
import { reservaService } from '../services/reservaService'
import type { Cliente } from '../types/cliente'
import type { Ambiente } from '../types/evento'
import type { DisponibilidadAmbiente, Reserva } from '../types/reserva'
import { horaLocalHm, hoyIso } from '../utils/fechaHora'
import Button from 'primevue/button'
import Select from 'primevue/select'
import Dialog from 'primevue/dialog'
import Message from 'primevue/message'
import TablaListado from '../components/TablaListado.vue'
import Column from 'primevue/column'
import Tag from 'primevue/tag'
import InputNumber from 'primevue/inputnumber'
import EncabezadoPagina from '../components/EncabezadoPagina.vue'

const auth = useAuthStore()
const route = useRoute()
const isStaff = computed(() => auth.rol === 'Admin' || auth.rol === 'Empleado')
const isCliente = computed(() => auth.rol === 'Cliente')
const esHistorial = computed(() => route.name === 'reservas-historial')
const esHistorialCliente = computed(() => isCliente.value && esHistorial.value)
const esHistorialStaff = computed(() => isStaff.value && esHistorial.value)

const ambientes = ref<Ambiente[]>([])
const clientes = ref<Cliente[]>([])
const reservas = ref<Reserva[]>([])
const loading = ref(false)
const error = ref<string | null>(null)
const avisoCatalogo = ref<string | null>(null)
const rangoAviso = ref<string | null>(null)
const success = ref<string | null>(null)
const dialogVisible = ref(false)
const editingId = ref<number | null>(null)
const dialogHeader = computed(() => (editingId.value ? 'Editar reserva' : 'Nueva reserva'))
const confirmVisible = ref(false)
const pendingEstado = ref<{ reserva: Reserva; estado: 'Cancelada' | 'Finalizada' } | null>(null)
const confirmTitle = computed(() =>
  pendingEstado.value?.estado === 'Finalizada' ? 'Finalizar reserva' : 'Cancelar reserva',
)
const confirmMessage = computed(() => {
  if (!pendingEstado.value) return ''
  return pendingEstado.value.estado === 'Finalizada'
    ? '¿Estás seguro de finalizar esta reserva?'
    : '¿Estás seguro de cancelar esta reserva?'
})
const confirmActionLabel = computed(() =>
  pendingEstado.value?.estado === 'Finalizada' ? 'Finalizar' : 'Cancelar reserva',
)

const filters = reactive({
  fecha: todayIso(),
  ambienteId: 'todos' as 'todos' | number,
  clienteId: 'todos' as 'todos' | number,
  horaDesde: '',
})

const cupo = reactive({
  fecha: todayIso(),
  horaInicio: '',
  ambienteId: null as number | null,
  personas: 2,
})

const form = reactive({
  ambienteId: null as number | null,
  fecha: todayIso(),
  horaInicio: '20:00',
  personas: 2,
  clienteId: null as number | null,
})

const disponibilidad = ref<DisponibilidadAmbiente | null>(null)
const previewError = ref<string | null>(null)
const cupoDisponibilidad = ref<DisponibilidadAmbiente | null>(null)
const cupoPorAmbientes = ref<DisponibilidadAmbiente[]>([])
const cupoAviso = ref<string | null>(null)
const cupoError = ref<string | null>(null)

const ocupacionStaff = ref<DisponibilidadAmbiente[]>([])
const ocupacionAviso = ref<string | null>(null)
const ocupacionError = ref<string | null>(null)

const clienteOptions = computed(() =>
  clientes.value.map((c) => ({
    label: `${c.nombre} · ${c.telefono}`,
    value: c.id,
  })),
)

const filtroClienteOptions = computed(() => [
  { label: 'Todos', value: 'todos' as const },
  ...clienteOptions.value,
])

const ambienteOptions = computed(() =>
  ambientes.value.map((a) => ({
    label: a.nombre,
    value: a.id,
  })),
)

const filtroAmbienteOptions = computed(() => [
  { label: 'Todos', value: 'todos' as const },
  ...ambienteOptions.value,
])

const ambienteElegido = computed(() => ambientes.value.find((a) => a.id === form.ambienteId) ?? null)
const topeAmbiente = computed(() => ambienteElegido.value?.capacidadMaxima ?? 100)

const totalPersonasEnLocal = computed(() =>
  cupoPorAmbientes.value.reduce((suma, item) => suma + item.personasOcupadas, 0),
)

const cupoAmbienteAlternativo = computed(() => {
  if (!cupoDisponibilidad.value?.alcanza && cupo.ambienteId) {
    return cupoPorAmbientes.value.find(
      (item) => item.ambienteId !== cupo.ambienteId && item.alcanza,
    )
  }
  return undefined
})

function todayIso() {
  return hoyIso()
}

function fechaLabel(iso: string) {
  const day = iso.slice(0, 10)
  const [y, m, d] = day.split('-')
  if (!y || !m || !d) return iso
  return `${d}/${m}/${y}`
}

function horaCorta(value: string) {
  return value?.slice(0, 5) ?? ''
}

function porcentajeOcupacion(item: DisponibilidadAmbiente) {
  if (!item.capacidadMaxima) return 0
  return Math.min(100, Math.round((item.personasOcupadas / item.capacidadMaxima) * 100))
}

type NivelOcupacion = 'ok' | 'warn' | 'danger'

function nivelOcupacion(item: DisponibilidadAmbiente): NivelOcupacion {
  if (item.capacidadDisponible <= 0) return 'danger'
  const pct = porcentajeOcupacion(item)
  if (pct >= 90) return 'danger'
  if (pct >= 70) return 'warn'
  return 'ok'
}

function etiquetaOcupacion(item: DisponibilidadAmbiente) {
  if (item.capacidadDisponible <= 0) return 'Sin cupo'
  const nivel = nivelOcupacion(item)
  if (nivel === 'danger') return 'Casi lleno'
  if (nivel === 'warn') return 'Ocupación media'
  return 'Cupo holgado'
}

function severidadOcupacion(item: DisponibilidadAmbiente) {
  const nivel = nivelOcupacion(item)
  if (nivel === 'ok') return 'success'
  if (nivel === 'warn') return 'warn'
  return 'danger'
}

/** Confirmada y todavía no llegó Fecha+HoraFin en hora del restaurante. */
function reservaSigueVigente(reserva: Reserva, now = new Date()) {
  if (reserva.estado !== 'Confirmada') return false
  const fecha = fechaIso(reserva.fecha)
  const horaFin = horaCorta(reserva.horaFin)
  const hoy = todayIso()
  if (fecha > hoy) return true
  if (fecha < hoy) return false
  return horaFin > horaLocalHm(now)
}

const reservasVisibles = computed(() => {
  if (!esHistorial.value && (isCliente.value || isStaff.value)) {
    return reservas.value.filter((r) => reservaSigueVigente(r))
  }
  if (esHistorialStaff.value) {
    return reservas.value.filter((r) => !reservaSigueVigente(r))
  }
  return reservas.value
})

function toApiTime(value: string) {
  return value.length === 5 ? `${value}:00` : value
}

function estadoSeverity(estado: string) {
  switch (estado) {
    case 'Confirmada':
      return 'success'
    case 'Cancelada':
      return 'danger'
    case 'Finalizada':
      return 'secondary'
    default:
      return 'info'
  }
}

function apiMessage(e: unknown, fallback: string) {
  return (
    (e as { response?: { data?: { message?: string } } })?.response?.data?.message ?? fallback
  )
}

async function loadAmbientes() {
  const { data } = await ambienteService.list()
  ambientes.value = data
}

let previewSeq = 0

async function previsualizarDisponibilidad() {
  const seq = ++previewSeq
  disponibilidad.value = null
  previewError.value = null
  if (!dialogVisible.value || !form.ambienteId || !form.personas || !form.fecha || !form.horaInicio) {
    return
  }
  try {
    const { data } = await reservaService.disponibilidad({
      ambienteId: form.ambienteId,
      personas: form.personas,
      fecha: form.fecha,
      horaInicio: toApiTime(form.horaInicio),
      reservaId: editingId.value ?? undefined,
    })
    if (seq !== previewSeq) return
    disponibilidad.value = data
  } catch (e: unknown) {
    if (seq !== previewSeq) return
    previewError.value = apiMessage(e, 'No se pudo consultar el cupo del ambiente.')
  }
}

async function loadClientes() {
  if (!isStaff.value) return
  try {
    const { data } = await clienteService.list({ activo: true })
    clientes.value = data
    avisoCatalogo.value = null
  } catch {
    clientes.value = []
    filters.clienteId = 'todos'
    avisoCatalogo.value = 'No se pudo cargar el catálogo de clientes.'
  }
}

let loadSeq = 0
let skipFilterWatch = false
let cupoSeq = 0
let skipCupoWatch = false
let ocupacionSeq = 0

async function load() {
  const seq = ++loadSeq
  loading.value = true
  error.value = null
  try {
    if (isStaff.value) {
      if (!filters.fecha) {
        rangoAviso.value = 'Elegí la fecha de la agenda.'
        reservas.value = []
        return
      }
      rangoAviso.value = null
      const { data } = await reservaService.list({
        fecha: filters.fecha,
        ambienteId: filters.ambienteId !== 'todos' ? filters.ambienteId : undefined,
        clienteId: filters.clienteId !== 'todos' ? filters.clienteId : undefined,
        horaDesde: filters.horaDesde || undefined,
      })
      if (seq !== loadSeq) return
      reservas.value = data
    } else {
      rangoAviso.value = null
      const { data } = await reservaService.list()
      if (seq !== loadSeq) return
      reservas.value = data
    }
  } catch (e: unknown) {
    if (seq !== loadSeq) return
    error.value = apiMessage(e, 'No se pudieron cargar las reservas.')
  } finally {
    if (seq === loadSeq) loading.value = false
  }
}

function cupoIncompleto() {
  return !cupo.fecha || !cupo.horaInicio
}

function barraCupoListaParaCopiar() {
  return Boolean(
    cupo.fecha &&
      cupo.horaInicio &&
      cupo.ambienteId &&
      cupo.personas &&
      cupo.personas >= 1 &&
      cupo.personas <= 100,
  )
}

async function consultarOcupacionStaff() {
  const seq = ++ocupacionSeq
  ocupacionStaff.value = []
  ocupacionError.value = null
  if (!isStaff.value || esHistorialStaff.value) return
  if (!filters.fecha) {
    ocupacionAviso.value = null
    return
  }
  if (!filters.horaDesde) {
    ocupacionAviso.value = 'Completá la hora desde para ver la ocupación por ambiente.'
    return
  }
  if (!ambientes.value.length) {
    ocupacionAviso.value = null
    return
  }
  ocupacionAviso.value = null
  try {
    const queryBase = {
      personas: 1,
      fecha: filters.fecha,
      horaInicio: toApiTime(filters.horaDesde),
    }
    const results = await Promise.all(
      ambientes.value.map((ambiente) =>
        reservaService
          .disponibilidad({ ...queryBase, ambienteId: ambiente.id })
          .then((response) => response.data),
      ),
    )
    if (seq !== ocupacionSeq) return
    ocupacionStaff.value = results
  } catch (e: unknown) {
    if (seq !== ocupacionSeq) return
    ocupacionError.value = apiMessage(e, 'No se pudo consultar la ocupación del ambiente.')
  }
}

async function consultarCupoCliente() {
  const seq = ++cupoSeq
  cupoDisponibilidad.value = null
  cupoPorAmbientes.value = []
  cupoError.value = null
  if (!isCliente.value) return
  if (cupoIncompleto()) {
    cupoAviso.value = 'Completá el día y el horario para ver el cupo.'
    return
  }
  if (!cupo.personas || cupo.personas < 1 || cupo.personas > 100) {
    cupoAviso.value = null
    return
  }
  if (!ambientes.value.length) {
    cupoAviso.value = null
    return
  }
  cupoAviso.value = null
  try {
    const queryBase = {
      personas: cupo.personas,
      fecha: cupo.fecha,
      horaInicio: toApiTime(cupo.horaInicio),
    }
    const results = await Promise.all(
      ambientes.value.map((ambiente) =>
        reservaService
          .disponibilidad({ ...queryBase, ambienteId: ambiente.id })
          .then((response) => response.data),
      ),
    )
    if (seq !== cupoSeq) return
    cupoPorAmbientes.value = results
    if (!cupo.ambienteId && ambientes.value[0]) {
      cupo.ambienteId = ambientes.value[0].id
    }
    cupoDisponibilidad.value =
      results.find((item) => item.ambienteId === cupo.ambienteId) ?? results[0] ?? null
  } catch (e: unknown) {
    if (seq !== cupoSeq) return
    cupoError.value = apiMessage(e, 'No se pudo consultar el cupo del ambiente.')
  }
}

function aplicarDefaultsCupo() {
  cupo.fecha = todayIso()
  cupo.horaInicio = ''
  cupo.personas = 2
  cupo.ambienteId = ambientes.value[0]?.id ?? null
}

async function limpiarFiltros() {
  if (isCliente.value) {
    skipCupoWatch = true
    aplicarDefaultsCupo()
    cupoAviso.value = null
    cupoError.value = null
    cupoDisponibilidad.value = null
    cupoPorAmbientes.value = []
    await nextTick()
    skipCupoWatch = false
    cupoAviso.value = 'Completá el día y el horario para ver el cupo.'
    return
  }
  skipFilterWatch = true
  filters.fecha = todayIso()
  filters.ambienteId = 'todos'
  filters.clienteId = 'todos'
  filters.horaDesde = ''
  rangoAviso.value = null
  await nextTick()
  skipFilterWatch = false
  ocupacionStaff.value = []
  ocupacionAviso.value = null
  ocupacionError.value = null
  await load()
  await consultarOcupacionStaff()
}

function fechaIso(value: string) {
  return value.slice(0, 10)
}

function closeDialog() {
  dialogVisible.value = false
  error.value = null
  previewError.value = null
  disponibilidad.value = null
}

function openCreate() {
  error.value = null
  previewError.value = null
  disponibilidad.value = null
  editingId.value = null
  const copiarCupoCliente = isCliente.value && barraCupoListaParaCopiar()
  form.ambienteId = copiarCupoCliente ? cupo.ambienteId : (ambientes.value[0]?.id ?? null)
  form.fecha = isStaff.value
    ? filters.fecha || todayIso()
    : copiarCupoCliente
      ? cupo.fecha
      : todayIso()
  form.horaInicio = copiarCupoCliente ? cupo.horaInicio : '20:00'
  form.personas = copiarCupoCliente ? cupo.personas : 2
  form.clienteId = null
  dialogVisible.value = true
}

function openEdit(reserva: Reserva) {
  error.value = null
  previewError.value = null
  disponibilidad.value = null
  editingId.value = reserva.id
  form.ambienteId = reserva.ambienteId || ambientes.value[0]?.id || null
  form.fecha = fechaIso(reserva.fecha)
  form.horaInicio = horaCorta(reserva.horaInicio)
  form.personas = reserva.personas
  form.clienteId = reserva.clienteId
  dialogVisible.value = true
}

function validarFormulario(): string | null {
  if (!form.personas || form.personas <= 0) return 'Indicá la cantidad de personas.'
  if (form.personas > 100) return 'La cantidad de personas no puede superar 100.'
  if (!form.ambienteId) return 'Elegí el ambiente.'
  if (form.personas > topeAmbiente.value) {
    return `El ${ambienteElegido.value?.nombre ?? 'ambiente'} admite hasta ${topeAmbiente.value} personas.`
  }
  if (!form.fecha) return 'La fecha es obligatoria.'
  if (!form.horaInicio) return 'Completá el horario de llegada.'
  if (previewError.value) return previewError.value
  if (disponibilidad.value && !disponibilidad.value.alcanza) {
    const nombre = ambienteElegido.value?.nombre ?? 'ese ambiente'
    return `No hay capacidad libre en ${nombre} para ${form.personas} personas en ese horario. Quedan ${disponibilidad.value.capacidadDisponible}.`
  }
  if (isStaff.value && !form.clienteId) return 'Elegí un cliente activo.'
  return null
}

async function save() {
  error.value = null
  success.value = null
  await previsualizarDisponibilidad()
  const local = validarFormulario()
  if (local) {
    error.value = local
    return
  }
  const payload = {
    ambienteId: form.ambienteId!,
    fecha: form.fecha,
    horaInicio: toApiTime(form.horaInicio),
    personas: form.personas,
    clienteId: isStaff.value ? form.clienteId : undefined,
  }
  try {
    if (editingId.value) {
      await reservaService.update(editingId.value, payload)
      success.value = 'Reserva actualizada.'
    } else {
      await reservaService.create(payload)
      success.value = 'Reserva confirmada.'
    }
    closeDialog()
    editingId.value = null
    if (isStaff.value) {
      skipFilterWatch = true
      filters.fecha = form.fecha
      await nextTick()
      skipFilterWatch = false
    }
    await load()
  } catch (e: unknown) {
    const status = (e as { response?: { status?: number } })?.response?.status
    const fallback =
      status === 409
        ? 'No hay capacidad libre en ese ambiente para esas personas en ese horario.'
        : editingId.value
          ? 'No se pudo editar la reserva.'
          : 'No se pudo crear la reserva.'
    error.value = apiMessage(e, fallback)
  }
}

function pedirCambioEstado(reserva: Reserva, estado: 'Cancelada' | 'Finalizada') {
  pendingEstado.value = { reserva, estado }
  confirmVisible.value = true
}

function cancelarCambioEstado() {
  confirmVisible.value = false
  pendingEstado.value = null
}

async function confirmarCambioEstado() {
  if (!pendingEstado.value) return
  const { reserva, estado } = pendingEstado.value
  confirmVisible.value = false
  pendingEstado.value = null
  await cambiarEstado(reserva, estado)
}

async function cambiarEstado(reserva: Reserva, estado: 'Cancelada' | 'Finalizada') {
  error.value = null
  success.value = null
  try {
    await reservaService.cambiarEstado(reserva.id, estado)
    success.value = estado === 'Cancelada' ? 'Reserva cancelada.' : 'Reserva finalizada.'
    await load()
  } catch (e: unknown) {
    error.value = apiMessage(e, 'No se pudo cambiar el estado.')
  }
}

watch(
  () =>
    [filters.fecha, filters.ambienteId, filters.clienteId, filters.horaDesde] as const,
  () => {
    if (skipFilterWatch || !isStaff.value) return
    void load()
    void consultarOcupacionStaff()
  },
)

watch(
  () => [cupo.fecha, cupo.horaInicio, cupo.ambienteId, cupo.personas] as const,
  () => {
    if (skipCupoWatch || !isCliente.value || esHistorialCliente.value) return
    void consultarCupoCliente()
  },
)

watch(
  () => route.name,
  async () => {
    if (!isCliente.value) return
    if (esHistorialCliente.value) {
      cupoAviso.value = null
      cupoError.value = null
      return
    }
    if (!cupo.ambienteId) {
      skipCupoWatch = true
      aplicarDefaultsCupo()
      await nextTick()
      skipCupoWatch = false
    }
    await consultarCupoCliente()
  },
)

watch(
  () =>
    [
      dialogVisible.value,
      form.ambienteId,
      form.personas,
      form.fecha,
      form.horaInicio,
      editingId.value,
    ] as const,
  () => {
    void previsualizarDisponibilidad()
  },
)

onMounted(async () => {
  try {
    await loadAmbientes()
  } catch (e: unknown) {
    error.value = apiMessage(e, 'No se pudo cargar el catálogo de ambientes.')
  }
  if (isCliente.value) {
    skipCupoWatch = true
    aplicarDefaultsCupo()
    await nextTick()
    skipCupoWatch = false
    if (!esHistorialCliente.value) await consultarCupoCliente()
  }
  await loadClientes()
  await load()
  if (isStaff.value && !esHistorialStaff.value) {
    await consultarOcupacionStaff()
  }
})
</script>

<template>
  <div class="menu-page reservas-page">
    <EncabezadoPagina :titulo="esHistorial ? 'Historial de reservas' : 'Reservas'">
      <template #descripcion>
        <p>
          {{
            esHistorialCliente
              ? 'Todas tus reservas'
              : esHistorialStaff
                ? 'Reservas canceladas, finalizadas o confirmadas ya vencidas para la fecha y filtros elegidos.'
                : isCliente
                  ? 'Reservas confirmadas que todavía no vencieron. Podés consultar el cupo antes de reservar.'
                  : 'Agenda del día: solo reservas confirmadas vigentes. Indicá personas y ambiente; el cupo es la capacidad libre del ambiente, sin pasar el tope de 100.'
          }}
        </p>
      </template>
      <template #nav>
        <RouterLink to="/dashboard" class="back-link">← Menú principal</RouterLink>
        <RouterLink v-if="esHistorial" to="/reservas" class="back-link">← Reservas</RouterLink>
        <RouterLink v-if="!esHistorial && (isCliente || isStaff)" to="/reservas/historial" class="back-link">
          Ver historial
        </RouterLink>
      </template>
      <template #primary>
        <Button class="btn-nuevo-reserva" label="Nueva reserva" icon="pi pi-plus" @click="openCreate" />
      </template>
    </EncabezadoPagina>

    <Message v-if="error && !dialogVisible" severity="error" :closable="true" @close="error = null">{{ error }}</Message>
    <Message v-if="avisoCatalogo" severity="warn" :closable="true" @close="avisoCatalogo = null">{{
      avisoCatalogo
    }}</Message>
    <Message v-if="rangoAviso" severity="warn" :closable="true" @close="rangoAviso = null">{{
      rangoAviso
    }}</Message>
    <Message
      v-if="cupoAviso && isCliente && !esHistorialCliente"
      severity="warn"
      :closable="true"
      @close="cupoAviso = null"
      >{{ cupoAviso }}</Message
    >
    <Message
      v-if="cupoError && isCliente && !esHistorialCliente"
      severity="error"
      :closable="true"
      @close="cupoError = null"
      >{{ cupoError }}</Message
    >
    <Message v-if="success" severity="success" :closable="true" @close="success = null">{{
      success
    }}</Message>

    <section v-if="isStaff" class="filters filters-staff">
      <div class="filter-field filter-fecha-hora">
        <label for="fechaAgenda">Fecha y hora desde</label>
        <div class="fecha-hora-pair">
          <input id="fechaAgenda" v-model="filters.fecha" type="date" class="caja-fecha-input" />
          <input
            id="horaDesdeAgenda"
            v-model="filters.horaDesde"
            type="time"
            class="caja-fecha-input"
            aria-label="Hora desde"
          />
        </div>
      </div>
      <div class="filter-field">
        <label for="ambienteAgenda">Ambiente</label>
        <Select
          id="ambienteAgenda"
          v-model="filters.ambienteId"
          :options="filtroAmbienteOptions"
          option-label="label"
          option-value="value"
          class="w-full"
        />
      </div>
      <div class="filter-field">
        <label for="clienteAgenda">Cliente</label>
        <Select
          id="clienteAgenda"
          v-model="filters.clienteId"
          :options="filtroClienteOptions"
          option-label="label"
          option-value="value"
          class="w-full"
          filter
        />
      </div>
      <div class="filter-actions">
        <Button
          label="Limpiar filtros"
          icon="pi pi-filter-slash"
          severity="secondary"
          @click="limpiarFiltros"
        />
      </div>
    </section>

    <Message
      v-if="ocupacionAviso && isStaff && !esHistorialStaff"
      severity="warn"
      :closable="true"
      @close="ocupacionAviso = null"
      >{{ ocupacionAviso }}</Message
    >
    <Message
      v-if="ocupacionError && isStaff && !esHistorialStaff"
      severity="error"
      :closable="true"
      @close="ocupacionError = null"
      >{{ ocupacionError }}</Message
    >
    <section
      v-if="isStaff && !esHistorialStaff && ocupacionStaff.length"
      class="ocupacion-dashboard"
      aria-label="Ocupación por ambiente"
    >
      <header class="ocupacion-dashboard__header">
        <h2 class="ocupacion-dashboard__title">Ocupación por ambiente</h2>
        <p class="ocupacion-dashboard__meta">
          <span>{{ fechaLabel(filters.fecha) }}</span>
          <span class="ocupacion-dashboard__sep" aria-hidden="true">·</span>
          <span>desde {{ horaCorta(filters.horaDesde) }}</span>
          <span class="ocupacion-dashboard__nota">(pico concurrente)</span>
        </p>
      </header>
      <div class="ocupacion-cards">
        <article
          v-for="item in ocupacionStaff"
          :key="item.ambienteId"
          class="ocupacion-card"
          :class="`ocupacion-card--${nivelOcupacion(item)}`"
        >
          <div class="ocupacion-card__head">
            <h3 class="ocupacion-card__nombre">{{ item.ambienteNombre }}</h3>
            <Tag :value="etiquetaOcupacion(item)" :severity="severidadOcupacion(item)" />
          </div>
          <div class="ocupacion-card__numeros">
            <div class="ocupacion-card__stat">
              <span class="ocupacion-card__stat-val">{{ item.personasOcupadas }}</span>
              <span class="ocupacion-card__stat-lbl">ocupadas</span>
            </div>
            <div class="ocupacion-card__stat ocupacion-card__stat--centro">
              <span class="ocupacion-card__stat-val">/ {{ item.capacidadMaxima }}</span>
              <span class="ocupacion-card__stat-lbl">tope</span>
            </div>
            <div class="ocupacion-card__stat ocupacion-card__stat--derecha">
              <span class="ocupacion-card__stat-val">{{ item.capacidadDisponible }}</span>
              <span class="ocupacion-card__stat-lbl">cupo libre</span>
            </div>
          </div>
          <div
            class="ocupacion-bar"
            role="progressbar"
            :aria-valuenow="porcentajeOcupacion(item)"
            aria-valuemin="0"
            aria-valuemax="100"
            :aria-label="`Ocupación ${item.ambienteNombre}`"
          >
            <div
              class="ocupacion-bar__fill"
              :style="{ width: `${porcentajeOcupacion(item)}%` }"
            />
          </div>
          <p class="ocupacion-card__pct">{{ porcentajeOcupacion(item) }}% del tope ocupado</p>
        </article>
      </div>
    </section>

    <section v-if="isCliente && !esHistorialCliente" class="filters">
      <div class="filter-field">
        <label for="diaCupo">Día</label>
        <input id="diaCupo" v-model="cupo.fecha" type="date" class="caja-fecha-input" />
      </div>
      <div class="filter-field">
        <label for="horaCupo">Horario</label>
        <input id="horaCupo" v-model="cupo.horaInicio" type="time" class="caja-fecha-input" />
      </div>
      <div class="filter-field">
        <label for="ambienteCupo">Ambiente</label>
        <Select
          id="ambienteCupo"
          v-model="cupo.ambienteId"
          :options="ambienteOptions"
          option-label="label"
          option-value="value"
          class="w-full"
        />
      </div>
      <div class="filter-field">
        <label for="personasCupo">Personas</label>
        <InputNumber
          id="personasCupo"
          v-model="cupo.personas"
          :min="1"
          :max="100"
          show-buttons
          class="w-full"
        />
      </div>
      <div class="filter-actions">
        <Button
          label="Limpiar filtros"
          icon="pi pi-filter-slash"
          severity="secondary"
          @click="limpiarFiltros"
        />
      </div>
    </section>
    <div v-if="isCliente && !esHistorialCliente && cupoPorAmbientes.length" class="cupo-resumen">
      <p class="hint">
        En este horario hay
        <strong>{{ totalPersonasEnLocal }}</strong>
        personas confirmadas en total en el local (pico por ambiente).
      </p>
      <p
        v-for="item in cupoPorAmbientes"
        :key="item.ambienteId"
        class="hint"
        :class="{ 'cupo-ambiente-seleccionado': item.ambienteId === cupo.ambienteId }"
      >
        <strong>{{ item.ambienteNombre }}:</strong>
        {{ item.personasOcupadas }} personas ya reservadas/evento · tope
        {{ item.capacidadMaxima }} · cupo libre {{ item.capacidadDisponible }} ·
        {{
          item.alcanza
            ? `alcanza para ${cupo.personas} personas.`
            : `no alcanza para ${cupo.personas} personas.`
        }}
      </p>
      <p v-if="cupoDisponibilidad && !cupoDisponibilidad.alcanza && cupoAmbienteAlternativo" class="hint">
        Probá
        <Button
          type="button"
          link
          class="btn-ambiente-alternativo"
          :label="cupoAmbienteAlternativo.ambienteNombre"
          @click="cupo.ambienteId = cupoAmbienteAlternativo!.ambienteId"
        />
        (cupo libre {{ cupoAmbienteAlternativo.capacidadDisponible }}).
      </p>
    </div>

    <TablaListado :value="reservasVisibles" :loading="loading" data-key="id">
      <Column field="ambienteNombre" header="Ambiente" />
      <Column v-if="isStaff" field="clienteNombre" header="Cliente" />
      <Column header="Fecha">
        <template #body="{ data }">{{ fechaLabel(data.fecha) }}</template>
      </Column>
      <Column header="Horario">
        <template #body="{ data }">
          {{ horaCorta(data.horaInicio) }}
        </template>
      </Column>
      <Column field="personas" header="Personas" style="width: 6rem" />
      <Column header="Estado">
        <template #body="{ data }">
          <Tag :value="data.estado" :severity="estadoSeverity(data.estado)" />
        </template>
      </Column>
      <Column header="Acciones" style="width: 18rem">
        <template #body="{ data }">
          <div class="row-actions">
            <Button
              v-if="data.estado === 'Confirmada'"
              label="Editar"
              size="small"
              class="btn-editar"
              @click="openEdit(data)"
            />
            <Button
              v-if="data.estado === 'Confirmada'"
              label="Cancelar"
              size="small"
              class="btn-cancelar"
              @click="pedirCambioEstado(data, 'Cancelada')"
            />
            <Button
              v-if="isStaff && data.estado === 'Confirmada'"
              label="Finalizar"
              size="small"
              class="btn-finalizar"
              @click="pedirCambioEstado(data, 'Finalizada')"
            />
          </div>
        </template>
      </Column>
      <template #empty>
        {{
          esHistorialCliente
            ? 'Todavía no tenés reservas.'
            : esHistorialStaff
              ? 'No hay reservas en el historial para esa fecha y filtros.'
              : isCliente
                ? 'No tenés reservas confirmadas pendientes.'
                : 'No hay reservas confirmadas vigentes para esa fecha.'
        }}
      </template>
    </TablaListado>

    <Dialog
      v-model:visible="dialogVisible"
      :header="dialogHeader"
      modal
      :style="{ width: 'min(520px, 95vw)' }"
      @hide="closeDialog"
    >
      <form class="product-form" @submit.prevent="save">
        <Message v-if="error" severity="error" :closable="true" @close="error = null">{{ error }}</Message>
        <label v-if="isStaff" for="clienteReserva">Cliente</label>
        <Select
          v-if="isStaff"
          id="clienteReserva"
          v-model="form.clienteId"
          :options="clienteOptions"
          option-label="label"
          option-value="value"
          placeholder="Cliente activo"
          class="w-full"
          filter
        />

        <label for="personasReserva">Personas que vienen</label>
        <InputNumber
          id="personasReserva"
          v-model="form.personas"
          :min="1"
          :max="100"
          show-buttons
        />

        <label for="ambienteReserva">Ambiente</label>
        <Select
          id="ambienteReserva"
          v-model="form.ambienteId"
          :options="ambienteOptions"
          option-label="label"
          option-value="value"
          placeholder="Elegí el ambiente."
          class="w-full"
        />

        <p v-if="previewError" class="hint">{{ previewError }}</p>
        <p class="hint">
          Vienen {{ form.personas || 0 }}. Tope del ambiente: {{ topeAmbiente }}.
          <template v-if="disponibilidad">
            En este horario ya hay {{ disponibilidad.personasOcupadas }} personas confirmadas en
            {{ disponibilidad.ambienteNombre }}. Cupo libre: {{ disponibilidad.capacidadDisponible }}.
            {{ disponibilidad.alcanza ? 'Alcanza para esta reserva.' : 'No alcanza para esta reserva.' }}
          </template>
        </p>

        <label for="fechaReserva">Fecha</label>
        <input id="fechaReserva" v-model="form.fecha" type="date" class="caja-fecha-input" required />

        <label for="inicioReserva">Hora de llegada</label>
        <input id="inicioReserva" v-model="form.horaInicio" type="time" class="caja-fecha-input" required />

        <div class="form-actions product-form-actions">
          <Button type="button" label="Cerrar" severity="secondary" text class="btn-cancelar" @click="closeDialog" />
          <Button type="submit" :label="editingId ? 'Guardar' : 'Confirmar'" />
        </div>
      </form>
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
        <Button
          type="button"
          label="Cancelar"
          severity="secondary"
          class="btn-cancelar"
          @click="cancelarCambioEstado"
        />
        <Button
          type="button"
          :label="confirmActionLabel"
          :severity="pendingEstado?.estado === 'Cancelada' ? 'danger' : 'success'"
          @click="confirmarCambioEstado"
        />
      </div>
    </Dialog>
  </div>
</template>

<style scoped>
.cupo-resumen .hint {
  margin: 0.35rem 0;
}

.cupo-ambiente-seleccionado {
  border-left: 3px solid var(--p-primary-color, #b8860b);
  padding-left: 0.5rem;
}

.reservas-page :deep(.btn-ambiente-alternativo) {
  padding: 0;
  vertical-align: baseline;
}

.ocupacion-dashboard {
  margin: 0 0 1.25rem;
  padding: 1rem 1.1rem;
  background: var(--patio-panel-strong);
  border: 1px solid var(--patio-line);
  border-radius: 12px;
}

.ocupacion-dashboard__header {
  margin-bottom: 0.85rem;
}

.ocupacion-dashboard__title {
  margin: 0 0 0.25rem;
  font-family: var(--patio-font-display);
  font-size: 1rem;
  font-weight: 600;
  color: var(--patio-contrast);
}

.ocupacion-dashboard__meta {
  margin: 0;
  font-size: 0.9rem;
  color: var(--patio-muted);
}

.ocupacion-dashboard__sep {
  margin: 0 0.35rem;
}

.ocupacion-dashboard__nota {
  margin-left: 0.35rem;
  font-size: 0.85rem;
  color: var(--patio-disabled);
}

.ocupacion-cards {
  display: grid;
  grid-template-columns: repeat(auto-fit, minmax(min(100%, 15rem), 1fr));
  gap: 0.75rem;
}

.ocupacion-card {
  padding: 0.85rem 1rem;
  background: var(--patio-panel);
  border: 1px solid var(--patio-line);
  border-radius: 10px;
  border-left-width: 4px;
}

.ocupacion-card--ok {
  border-left-color: var(--patio-success);
}

.ocupacion-card--warn {
  border-left-color: var(--patio-warn);
}

.ocupacion-card--danger {
  border-left-color: var(--patio-danger);
}

.ocupacion-card__head {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 0.5rem;
  margin-bottom: 0.65rem;
}

.ocupacion-card__nombre {
  margin: 0;
  font-size: 0.95rem;
  font-weight: 700;
  color: var(--patio-contrast);
}

.ocupacion-card__numeros {
  display: grid;
  grid-template-columns: 1fr auto 1fr;
  gap: 0.35rem;
  margin-bottom: 0.65rem;
  align-items: end;
}

.ocupacion-card__stat {
  display: flex;
  flex-direction: column;
  gap: 0.1rem;
}

.ocupacion-card__stat--centro {
  text-align: center;
  color: var(--patio-muted);
}

.ocupacion-card__stat--derecha {
  text-align: right;
}

.ocupacion-card__stat-val {
  font-size: 1.15rem;
  font-weight: 700;
  line-height: 1.2;
  color: var(--patio-contrast);
}

.ocupacion-card__stat--centro .ocupacion-card__stat-val {
  font-size: 0.95rem;
  font-weight: 600;
}

.ocupacion-card__stat-lbl {
  font-size: 0.72rem;
  font-weight: 600;
  text-transform: uppercase;
  letter-spacing: 0.03em;
  color: var(--patio-muted);
}

.ocupacion-bar {
  height: 0.55rem;
  border-radius: 999px;
  background: color-mix(in srgb, var(--patio-line) 55%, var(--patio-panel-strong));
  overflow: hidden;
}

.ocupacion-bar__fill {
  height: 100%;
  border-radius: inherit;
  transition: width 0.25s ease;
}

.ocupacion-card--ok .ocupacion-bar__fill {
  background: linear-gradient(90deg, var(--patio-success), color-mix(in srgb, var(--patio-success) 75%, #fff));
}

.ocupacion-card--warn .ocupacion-bar__fill {
  background: linear-gradient(90deg, var(--patio-warn), color-mix(in srgb, var(--patio-warn) 80%, #fff));
}

.ocupacion-card--danger .ocupacion-bar__fill {
  background: linear-gradient(90deg, var(--patio-danger), color-mix(in srgb, var(--patio-danger) 78%, #fff));
}

.ocupacion-card__pct {
  margin: 0.4rem 0 0;
  font-size: 0.78rem;
  color: var(--patio-muted);
  text-align: right;
}
</style>
