<script setup lang="ts">
import { computed, nextTick, onMounted, reactive, ref, watch } from 'vue'
import { clienteService } from '../services/clienteService'
import { ambienteService, eventoService } from '../services/eventoService'
import { mesaService } from '../services/reservaService'
import type { Cliente } from '../types/cliente'
import type { Ambiente, Evento } from '../types/evento'
import type { AsignacionMesas, Mesa } from '../types/reserva'
import Button from 'primevue/button'
import Select from 'primevue/select'
import Dialog from 'primevue/dialog'
import Message from 'primevue/message'
import DataTable from 'primevue/datatable'
import Column from 'primevue/column'
import Tag from 'primevue/tag'
import InputNumber from 'primevue/inputnumber'

const ambientes = ref<Ambiente[]>([])
const mesasAmbiente = ref<Mesa[]>([])
const clientes = ref<Cliente[]>([])
const eventos = ref<Evento[]>([])
const loading = ref(false)
const error = ref<string | null>(null)
const avisoCatalogo = ref<string | null>(null)
const rangoAviso = ref<string | null>(null)
const success = ref<string | null>(null)
const dialogVisible = ref(false)
const editingId = ref<number | null>(null)
const dialogHeader = computed(() => (editingId.value ? 'Editar evento' : 'Nuevo evento'))

const filters = reactive({
  fecha: todayIso(),
  ambienteId: 'todos' as 'todos' | number,
})

const form = reactive({
  personas: 2,
  ambienteId: null as number | null,
  clienteId: null as number | null,
  fecha: todayIso(),
  horaInicio: '20:00',
  horaFin: '21:30',
})

const asignacion = ref<AsignacionMesas | null>(null)
const previewError = ref<string | null>(null)

const ambienteOptions = computed(() =>
  ambientes.value.map((a) => ({
    label: `${a.nombre} · tope ${a.capacidadMaxima}`,
    value: a.id,
  })),
)

const filtroAmbienteOptions = computed(() => [
  { label: 'Todos', value: 'todos' as const },
  ...ambienteOptions.value,
])

const clienteOptions = computed(() =>
  clientes.value.map((c) => ({
    label: `${c.nombre} · ${c.telefono}`,
    value: c.id,
  })),
)

const ambienteElegido = computed(() => ambientes.value.find((a) => a.id === form.ambienteId) ?? null)
const topeAmbiente = computed(() => ambienteElegido.value?.capacidadMaxima ?? 100)
const ambienteSinMesas = computed(() => Boolean(form.ambienteId) && mesasAmbiente.value.length === 0)
const mesasAsignadas = computed(() => asignacion.value?.mesas ?? [])
const capacidadAsignada = computed(() => asignacion.value?.capacidadTotal ?? 0)

function todayIso() {
  const d = new Date()
  const month = String(d.getMonth() + 1).padStart(2, '0')
  const day = String(d.getDate()).padStart(2, '0')
  return `${d.getFullYear()}-${month}-${day}`
}

function horaCorta(value: string) {
  return value?.slice(0, 5) ?? ''
}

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

function etiquetaMesas(evento: Evento) {
  return (evento.mesas ?? []).map((mesa) => mesa.numero).join(', ')
}

async function loadAmbientes() {
  const { data } = await ambienteService.list()
  ambientes.value = data
}

async function loadMesasDelAmbiente(ambienteId: number | null) {
  if (!ambienteId) {
    mesasAmbiente.value = []
    return
  }
  const { data } = await mesaService.list(ambienteId)
  mesasAmbiente.value = data
}

let previewSeq = 0

async function previsualizarAsignacion() {
  const seq = ++previewSeq
  asignacion.value = null
  previewError.value = null
  if (!dialogVisible.value || !form.ambienteId || !form.personas || !form.fecha || !form.horaInicio || !form.horaFin) {
    return
  }
  if (form.horaFin <= form.horaInicio) return
  try {
    const { data } = await eventoService.asignacion({
      ambienteId: form.ambienteId,
      personas: form.personas,
      fecha: form.fecha,
      horaInicio: toApiTime(form.horaInicio),
      horaFin: toApiTime(form.horaFin),
      eventoId: editingId.value ?? undefined,
    })
    if (seq !== previewSeq) return
    asignacion.value = data
  } catch (e: unknown) {
    if (seq !== previewSeq) return
    previewError.value = apiMessage(e, 'No se pudieron asignar mesas para esas personas.')
  }
}

async function loadClientes() {
  try {
    const { data } = await clienteService.list({ activo: true })
    clientes.value = data
    avisoCatalogo.value = null
  } catch {
    clientes.value = []
    avisoCatalogo.value = 'No se pudo cargar el catálogo de clientes.'
  }
}

let loadSeq = 0
let skipFilterWatch = false
let skipAmbienteWatch = false

async function load() {
  const seq = ++loadSeq
  loading.value = true
  error.value = null
  try {
    if (!filters.fecha) {
      rangoAviso.value = 'Elegí la fecha de la agenda.'
      eventos.value = []
      return
    }
    rangoAviso.value = null
    const { data } = await eventoService.list({
      fecha: filters.fecha,
      ambienteId: filters.ambienteId !== 'todos' ? filters.ambienteId : undefined,
    })
    if (seq !== loadSeq) return
    eventos.value = data
  } catch (e: unknown) {
    if (seq !== loadSeq) return
    error.value = apiMessage(e, 'No se pudieron cargar los eventos.')
  } finally {
    if (seq === loadSeq) loading.value = false
  }
}

async function limpiarFiltros() {
  skipFilterWatch = true
  filters.fecha = todayIso()
  filters.ambienteId = 'todos'
  rangoAviso.value = null
  await nextTick()
  skipFilterWatch = false
  await load()
}

function fechaIso(value: string) {
  return value.slice(0, 10)
}

function closeDialog() {
  dialogVisible.value = false
  error.value = null
  previewError.value = null
  asignacion.value = null
}

async function openCreate() {
  error.value = null
  editingId.value = null
  skipAmbienteWatch = true
  form.personas = 2
  form.ambienteId = null
  form.clienteId = null
  previewError.value = null
  asignacion.value = null
  form.fecha = filters.fecha || todayIso()
  form.horaInicio = '20:00'
  form.horaFin = '21:30'
  mesasAmbiente.value = []
  await nextTick()
  skipAmbienteWatch = false
  dialogVisible.value = true
}

async function openEdit(evento: Evento) {
  error.value = null
  editingId.value = evento.id
  skipAmbienteWatch = true
  form.personas = evento.personas
  form.ambienteId = evento.ambienteId
  form.clienteId = evento.clienteId
  previewError.value = null
  asignacion.value = null
  form.fecha = fechaIso(evento.fecha)
  form.horaInicio = horaCorta(evento.horaInicio)
  form.horaFin = horaCorta(evento.horaFin)
  try {
    await loadMesasDelAmbiente(evento.ambienteId)
  } catch (e: unknown) {
    error.value = apiMessage(e, 'No se pudieron cargar las mesas del ambiente.')
  }
  await nextTick()
  skipAmbienteWatch = false
  dialogVisible.value = true
}

function validarFormulario(): string | null {
  if (!form.personas || form.personas <= 0) return 'Indicá la cantidad de personas.'
  if (form.personas > 100) return 'La cantidad de personas no puede superar 100.'
  if (form.personas > topeAmbiente.value) {
    return `El ambiente admite hasta ${topeAmbiente.value} personas.`
  }
  if (!form.ambienteId) return 'Elegí el ambiente.'
  if (ambienteSinMesas.value) return 'Este ambiente no tiene mesas.'
  if (previewError.value) return previewError.value
  if (!asignacion.value || asignacion.value.mesas.length === 0) {
    return 'No hay mesas asignadas para esas personas.'
  }
  if (!form.clienteId) return 'Elegí un cliente activo.'
  if (!form.fecha) return 'La fecha es obligatoria.'
  if (!form.horaInicio || !form.horaFin) return 'Completá el horario.'
  if (form.horaFin <= form.horaInicio) return 'La hora de fin debe ser posterior a la de inicio.'
  return null
}

async function save() {
  error.value = null
  success.value = null
  const local = validarFormulario()
  if (local) {
    error.value = local
    return
  }
  const payload = {
    clienteId: form.clienteId!,
    ambienteId: form.ambienteId!,
    personas: form.personas,
    fecha: form.fecha,
    horaInicio: toApiTime(form.horaInicio),
    horaFin: toApiTime(form.horaFin),
  }
  try {
    if (editingId.value) {
      await eventoService.update(editingId.value, payload)
      success.value = 'Evento actualizado.'
    } else {
      await eventoService.create(payload)
      success.value = 'Evento confirmado.'
    }
    dialogVisible.value = false
    editingId.value = null
    skipFilterWatch = true
    filters.fecha = form.fecha
    await nextTick()
    skipFilterWatch = false
    await load()
  } catch (e: unknown) {
    const status = (e as { response?: { status?: number } })?.response?.status
    const fallback =
      status === 409
        ? 'Alguna mesa está ocupada por una reserva o un evento confirmado en ese horario.'
        : editingId.value
          ? 'No se pudo editar el evento.'
          : 'No se pudo crear el evento.'
    error.value = apiMessage(e, fallback)
  }
}

async function cambiarEstado(evento: Evento, estado: 'Cancelada' | 'Finalizada') {
  error.value = null
  success.value = null
  try {
    await eventoService.cambiarEstado(evento.id, estado)
    success.value = estado === 'Cancelada' ? 'Evento cancelado.' : 'Evento finalizado.'
    await load()
  } catch (e: unknown) {
    error.value = apiMessage(e, 'No se pudo cambiar el estado.')
  }
}

watch(
  () => [filters.fecha, filters.ambienteId] as const,
  () => {
    if (skipFilterWatch) return
    void load()
  },
)

watch(
  () => form.ambienteId,
  async (ambienteId, anterior) => {
    if (skipAmbienteWatch) return
    if (ambienteId === anterior) return
    try {
      await loadMesasDelAmbiente(ambienteId)
    } catch (e: unknown) {
      mesasAmbiente.value = []
      error.value = apiMessage(e, 'No se pudieron cargar las mesas del ambiente.')
    }
    void previsualizarAsignacion()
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
      form.horaFin,
      editingId.value,
    ] as const,
  () => {
    void previsualizarAsignacion()
  },
)

onMounted(async () => {
  try {
    await loadAmbientes()
  } catch (e: unknown) {
    error.value = apiMessage(e, 'No se pudo cargar el catálogo de ambientes.')
  }
  await loadClientes()
  await load()
})
</script>

<template>
  <div class="menu-page">
    <header class="menu-header">
      <div>
        <h1>Eventos</h1>
        <p>Agenda del día. Indicá personas y ambiente: las mesas se asignan solas, sin pasar el tope del ambiente.</p>
      </div>
      <div class="header-actions">
        <RouterLink to="/dashboard" class="back-link">← Dashboard</RouterLink>
        <Button label="Nuevo evento" icon="pi pi-plus" @click="openCreate" />
      </div>
    </header>

    <Message v-if="error && !dialogVisible" severity="error" :closable="true" @close="error = null">{{ error }}</Message>
    <Message v-if="avisoCatalogo" severity="warn" :closable="true" @close="avisoCatalogo = null">{{
      avisoCatalogo
    }}</Message>
    <Message v-if="rangoAviso" severity="warn" :closable="true" @close="rangoAviso = null">{{
      rangoAviso
    }}</Message>
    <Message v-if="success" severity="success" :closable="true" @close="success = null">{{
      success
    }}</Message>

    <section class="filters">
      <div class="filter-field">
        <label for="fechaAgendaEvento">Fecha</label>
        <input id="fechaAgendaEvento" v-model="filters.fecha" type="date" class="caja-fecha-input" />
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
      <div class="filter-actions">
        <Button label="Ver agenda" icon="pi pi-search" :loading="loading" @click="load" />
        <Button
          label="Limpiar filtros"
          icon="pi pi-filter-slash"
          severity="secondary"
          @click="limpiarFiltros"
        />
      </div>
    </section>

    <DataTable :value="eventos" :loading="loading" striped-rows class="menu-table" data-key="id">
      <Column header="Horario">
        <template #body="{ data }">
          {{ horaCorta(data.horaInicio) }} – {{ horaCorta(data.horaFin) }}
        </template>
      </Column>
      <Column field="clienteNombre" header="Cliente" />
      <Column field="personas" header="Personas" style="width: 6rem" />
      <Column field="ambienteNombre" header="Ambiente" />
      <Column header="Mesas" style="width: 8rem">
        <template #body="{ data }">{{ etiquetaMesas(data) }}</template>
      </Column>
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
              text
              @click="openEdit(data)"
            />
            <Button
              v-if="data.estado === 'Confirmada'"
              label="Cancelar"
              size="small"
              severity="danger"
              text
              @click="cambiarEstado(data, 'Cancelada')"
            />
            <Button
              v-if="data.estado === 'Confirmada'"
              label="Finalizar"
              size="small"
              severity="secondary"
              text
              @click="cambiarEstado(data, 'Finalizada')"
            />
          </div>
        </template>
      </Column>
      <template #empty>No hay eventos para esa fecha.</template>
    </DataTable>

    <Dialog
      v-model:visible="dialogVisible"
      :header="dialogHeader"
      modal
      :style="{ width: 'min(520px, 95vw)' }"
      @hide="closeDialog"
    >
      <form class="product-form" @submit.prevent="save">
        <Message v-if="error" severity="error" :closable="true" @close="error = null">{{ error }}</Message>

        <label for="personasEvento">Personas que vienen</label>
        <InputNumber
          id="personasEvento"
          v-model="form.personas"
          :min="1"
          :max="100"
          show-buttons
        />

        <label for="ambienteEvento">Ambiente</label>
        <Select
          id="ambienteEvento"
          v-model="form.ambienteId"
          :options="ambienteOptions"
          option-label="label"
          option-value="value"
          placeholder="Elegí el ambiente."
          class="w-full"
        />

        <p v-if="ambienteSinMesas" class="hint">Este ambiente no tiene mesas.</p>
        <p v-if="previewError" class="hint">{{ previewError }}</p>
        <ul v-if="mesasAsignadas.length" class="mesa-resumen">
          <li v-for="mesa in mesasAsignadas" :key="mesa.id">
            <span>Mesa {{ mesa.numero }}</span>
            <span>entran {{ mesa.capacidad }}</span>
          </li>
          <li class="mesa-resumen-total">
            <span>Entran</span>
            <strong>{{ capacidadAsignada }}</strong>
          </li>
        </ul>
        <p class="hint">
          Vienen {{ form.personas || 0 }}. Tope del ambiente: {{ topeAmbiente }}.
          <template v-if="mesasAsignadas.length"> Las mesas asignadas entran {{ capacidadAsignada }}.</template>
        </p>

        <label for="clienteEvento">Cliente</label>
        <Select
          id="clienteEvento"
          v-model="form.clienteId"
          :options="clienteOptions"
          option-label="label"
          option-value="value"
          placeholder="Cliente activo"
          class="w-full"
          filter
        />

        <label for="fechaEvento">Fecha</label>
        <input id="fechaEvento" v-model="form.fecha" type="date" class="caja-fecha-input" required />

        <label for="inicioEvento">Hora inicio</label>
        <input id="inicioEvento" v-model="form.horaInicio" type="time" class="caja-fecha-input" required />

        <label for="finEvento">Hora fin</label>
        <input id="finEvento" v-model="form.horaFin" type="time" class="caja-fecha-input" required />

        <div class="form-actions">
          <Button type="button" label="Cerrar" severity="secondary" text @click="closeDialog" />
          <Button type="submit" :label="editingId ? 'Guardar' : 'Confirmar'" />
        </div>
      </form>
    </Dialog>
  </div>
</template>

<style scoped>
.mesa-opcion,
.mesa-resumen li {
  display: flex;
  justify-content: space-between;
  gap: 1rem;
  width: 100%;
}

.mesa-resumen {
  list-style: none;
  margin: 0.35rem 0 0;
  padding: 0.55rem 0.75rem;
  border: 1px solid #d6d3d1;
  border-radius: 8px;
  background: #fff;
  color: #1c1917;
}

.mesa-resumen li + li {
  margin-top: 0.35rem;
}

.mesa-resumen-total {
  margin-top: 0.45rem;
  padding-top: 0.45rem;
  border-top: 1px solid #e7e5e4;
  font-weight: 600;
}
</style>
