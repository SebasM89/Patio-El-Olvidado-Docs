<script setup lang="ts">
import { computed, nextTick, onMounted, reactive, ref, watch } from 'vue'
import { useAuthStore } from '../stores/auth'
import { clienteService } from '../services/clienteService'
import { ambienteService } from '../services/eventoService'
import { mesaService, reservaService } from '../services/reservaService'
import type { Cliente } from '../types/cliente'
import type { Ambiente } from '../types/evento'
import type { AsignacionMesas, Mesa, Reserva } from '../types/reserva'
import Button from 'primevue/button'
import Select from 'primevue/select'
import Dialog from 'primevue/dialog'
import Message from 'primevue/message'
import DataTable from 'primevue/datatable'
import Column from 'primevue/column'
import Tag from 'primevue/tag'
import InputNumber from 'primevue/inputnumber'

const auth = useAuthStore()
const isStaff = computed(() => auth.rol === 'Admin' || auth.rol === 'Empleado')
const isAdmin = computed(() => auth.rol === 'Admin')
const isCliente = computed(() => auth.rol === 'Cliente')

const mesas = ref<Mesa[]>([])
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

const filters = reactive({
  fecha: todayIso(),
  mesaId: 'todas' as 'todas' | number,
  clienteId: 'todos' as 'todos' | number,
  horaDesde: '',
  horaHasta: '',
})

const form = reactive({
  ambienteId: null as number | null,
  fecha: todayIso(),
  horaInicio: '20:00',
  horaFin: '21:30',
  personas: 2,
  clienteId: null as number | null,
})

const asignacion = ref<AsignacionMesas | null>(null)
const previewError = ref<string | null>(null)

const mesaDialogVisible = ref(false)
const mesaEditId = ref<number | null>(null)
const mesaError = ref<string | null>(null)
const mesaForm = reactive({
  numero: null as number | null,
  capacidad: null as number | null,
  ubicacion: '',
  ambienteId: null as number | null,
})

const mesaOptions = computed(() =>
  mesas.value.map((m) => ({
    label: `Mesa ${m.numero} · ${m.capacidad} pers.${m.ambienteNombre ? ` · ${m.ambienteNombre}` : ''}${m.ubicacion ? ` · ${m.ubicacion}` : ''}`,
    numero: m.numero,
    capacidad: m.capacidad,
    ubicacion: m.ubicacion,
    value: m.id,
  })),
)

const filtroMesaOptions = computed(() => [
  { label: 'Todas las mesas', value: 'todas' as const },
  ...mesaOptions.value,
])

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

const ambienteElegido = computed(() => ambientes.value.find((a) => a.id === form.ambienteId) ?? null)
const topeAmbiente = computed(() => ambienteElegido.value?.capacidadMaxima ?? 100)
const mesasAsignadas = computed(() => asignacion.value?.mesas ?? [])
const capacidadAsignada = computed(() => asignacion.value?.capacidadTotal ?? 0)

function todayIso() {
  const d = new Date()
  const month = String(d.getMonth() + 1).padStart(2, '0')
  const day = String(d.getDate()).padStart(2, '0')
  return `${d.getFullYear()}-${month}-${day}`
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

async function loadMesas() {
  const { data } = await mesaService.list()
  mesas.value = data
}

async function loadAmbientes() {
  const { data } = await ambienteService.list()
  ambientes.value = data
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
    const { data } = await reservaService.asignacion({
      ambienteId: form.ambienteId,
      personas: form.personas,
      fecha: form.fecha,
      horaInicio: toApiTime(form.horaInicio),
      horaFin: toApiTime(form.horaFin),
      reservaId: editingId.value ?? undefined,
    })
    if (seq !== previewSeq) return
    asignacion.value = data
  } catch (e: unknown) {
    if (seq !== previewSeq) return
    previewError.value = apiMessage(e, 'No se pudieron asignar mesas para esas personas.')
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

function horasInvalidas() {
  return Boolean(filters.horaDesde && filters.horaHasta && filters.horaHasta <= filters.horaDesde)
}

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
      if (horasInvalidas()) {
        rangoAviso.value = 'Hora hasta debe ser posterior a Hora desde.'
        reservas.value = []
        return
      }
      rangoAviso.value = null
      const { data } = await reservaService.list({
        fecha: filters.fecha,
        mesaId: filters.mesaId !== 'todas' ? filters.mesaId : undefined,
        clienteId: filters.clienteId !== 'todos' ? filters.clienteId : undefined,
        horaDesde: filters.horaDesde || undefined,
        horaHasta: filters.horaHasta || undefined,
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

async function limpiarFiltros() {
  skipFilterWatch = true
  filters.fecha = todayIso()
  filters.mesaId = 'todas'
  filters.clienteId = 'todos'
  filters.horaDesde = ''
  filters.horaHasta = ''
  rangoAviso.value = null
  await nextTick()
  skipFilterWatch = false
  await load()
}

function fechaIso(value: string) {
  return value.slice(0, 10)
}

function etiquetaMesas(reserva: Reserva) {
  const lista = reserva.mesas?.length ? reserva.mesas : [{ numero: reserva.mesaNumero }]
  return lista.map((mesa) => mesa.numero).join(', ')
}

function openMesa(mesa?: Mesa) {
  mesaError.value = null
  mesaEditId.value = mesa?.id ?? null
  mesaForm.numero = mesa?.numero ?? null
  mesaForm.capacidad = mesa?.capacidad ?? null
  mesaForm.ubicacion = mesa?.ubicacion ?? ''
  mesaForm.ambienteId = mesa?.ambienteId ?? ambientes.value[0]?.id ?? null
  mesaDialogVisible.value = true
}

async function saveMesa() {
  mesaError.value = null
  if (!mesaForm.numero || mesaForm.numero <= 0) {
    mesaError.value = 'El número de mesa debe ser mayor a cero.'
    return
  }
  if (!mesaForm.capacidad || mesaForm.capacidad <= 0) {
    mesaError.value = 'La capacidad debe ser mayor a cero.'
    return
  }
  if (!mesaForm.ambienteId) {
    mesaError.value = 'Elegí el ambiente.'
    return
  }
  const payload = {
    numero: mesaForm.numero,
    capacidad: mesaForm.capacidad,
    ubicacion: mesaForm.ubicacion.trim() || null,
    ambienteId: mesaForm.ambienteId,
  }
  try {
    if (mesaEditId.value) await mesaService.update(mesaEditId.value, payload)
    else await mesaService.create(payload)
    mesaDialogVisible.value = false
    success.value = mesaEditId.value ? 'Mesa actualizada.' : 'Mesa agregada.'
    await loadMesas()
  } catch (e: unknown) {
    mesaError.value = apiMessage(e, 'No se pudo guardar la mesa.')
  }
}

function closeDialog() {
  dialogVisible.value = false
  error.value = null
  previewError.value = null
  asignacion.value = null
}

function openCreate() {
  error.value = null
  previewError.value = null
  asignacion.value = null
  editingId.value = null
  form.ambienteId = ambientes.value[0]?.id ?? null
  form.fecha = isStaff.value ? filters.fecha || todayIso() : todayIso()
  form.horaInicio = '20:00'
  form.horaFin = '21:30'
  form.personas = 2
  form.clienteId = null
  dialogVisible.value = true
}

function openEdit(reserva: Reserva) {
  error.value = null
  previewError.value = null
  asignacion.value = null
  editingId.value = reserva.id
  form.ambienteId = reserva.ambienteId || ambientes.value[0]?.id || null
  form.fecha = fechaIso(reserva.fecha)
  form.horaInicio = horaCorta(reserva.horaInicio)
  form.horaFin = horaCorta(reserva.horaFin)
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
  if (!form.horaInicio || !form.horaFin) return 'Completá el horario.'
  if (form.horaFin <= form.horaInicio) return 'La hora de fin debe ser posterior a la de inicio.'
  if (previewError.value) return previewError.value
  if (!asignacion.value || asignacion.value.mesas.length === 0) {
    return 'No hay mesas asignadas para esas personas.'
  }
  if (isStaff.value && !form.clienteId) return 'Elegí un cliente activo.'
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
    ambienteId: form.ambienteId!,
    fecha: form.fecha,
    horaInicio: toApiTime(form.horaInicio),
    horaFin: toApiTime(form.horaFin),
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
        ? 'La mesa está ocupada o ya reservada en ese horario.'
        : editingId.value
          ? 'No se pudo editar la reserva.'
          : 'No se pudo crear la reserva.'
    error.value = apiMessage(e, fallback)
  }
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
    [filters.fecha, filters.mesaId, filters.clienteId, filters.horaDesde, filters.horaHasta] as const,
  () => {
    if (skipFilterWatch || !isStaff.value) return
    void load()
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
    await loadMesas()
  } catch (e: unknown) {
    error.value = apiMessage(e, 'No se pudo cargar el catálogo de mesas.')
  }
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
        <h1>Reservas</h1>
        <p>
          {{
            isCliente
              ? 'Indicá personas, ambiente, día y horario. Las mesas se asignan solas. Solo ves, editás y cancelás las tuyas.'
              : 'Agenda del día. Indicá personas y ambiente: las mesas se asignan solas, sin pasar el tope del ambiente.'
          }}
        </p>
      </div>
      <div class="header-actions">
        <RouterLink to="/dashboard" class="back-link">← Dashboard</RouterLink>
        <Button v-if="isAdmin" label="Nueva mesa" icon="pi pi-table" severity="secondary" @click="openMesa()" />
        <Button label="Nueva reserva" icon="pi pi-plus" @click="openCreate" />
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

    <section v-if="isStaff" class="filters">
      <div class="filter-field">
        <label for="fechaAgenda">Fecha</label>
        <input id="fechaAgenda" v-model="filters.fecha" type="date" class="caja-fecha-input" />
      </div>
      <div class="filter-field">
        <label for="mesaAgenda">Mesa</label>
        <Select
          id="mesaAgenda"
          v-model="filters.mesaId"
          :options="filtroMesaOptions"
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
      <div class="filter-field">
        <label for="horaDesdeAgenda">Hora desde</label>
        <input id="horaDesdeAgenda" v-model="filters.horaDesde" type="time" class="caja-fecha-input" />
      </div>
      <div class="filter-field">
        <label for="horaHastaAgenda">Hora hasta</label>
        <input id="horaHastaAgenda" v-model="filters.horaHasta" type="time" class="caja-fecha-input" />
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

    <DataTable :value="reservas" :loading="loading" striped-rows class="menu-table" data-key="id">
      <Column header="Mesas" style="width: 8rem">
        <template #body="{ data }">{{ etiquetaMesas(data) }}</template>
      </Column>
      <Column v-if="isStaff" field="clienteNombre" header="Cliente" />
      <Column header="Fecha">
        <template #body="{ data }">{{ fechaLabel(data.fecha) }}</template>
      </Column>
      <Column header="Horario">
        <template #body="{ data }">
          {{ horaCorta(data.horaInicio) }} – {{ horaCorta(data.horaFin) }}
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
              v-if="isStaff && data.estado === 'Confirmada'"
              label="Finalizar"
              size="small"
              severity="secondary"
              text
              @click="cambiarEstado(data, 'Finalizada')"
            />
          </div>
        </template>
      </Column>
      <template #empty>
        {{ isCliente ? 'Todavía no tenés reservas.' : 'No hay reservas para esa fecha.' }}
      </template>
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
        <ul v-if="mesasAsignadas.length" class="mesa-resumen">
          <li v-for="mesa in mesasAsignadas" :key="mesa.id">
            <span>Mesa {{ mesa.numero }}</span>
            <span>entran {{ mesa.capacidad }}</span>
          </li>
          <li class="mesa-resumen-total">
            <span>{{ mesasAsignadas.length === 1 ? 'Entra' : 'Juntas entran' }}</span>
            <strong>{{ capacidadAsignada }}</strong>
          </li>
        </ul>
        <p class="hint">
          Vienen {{ form.personas || 0 }}. Tope del ambiente: {{ topeAmbiente }}.
          <template v-if="mesasAsignadas.length"> Las mesas asignadas entran {{ capacidadAsignada }}.</template>
        </p>

        <label for="fechaReserva">Fecha</label>
        <input id="fechaReserva" v-model="form.fecha" type="date" class="caja-fecha-input" required />

        <label for="inicioReserva">Hora de inicio</label>
        <input id="inicioReserva" v-model="form.horaInicio" type="time" class="caja-fecha-input" required />

        <label for="finReserva">Hora de fin</label>
        <input id="finReserva" v-model="form.horaFin" type="time" class="caja-fecha-input" required />

        <div class="form-actions">
          <Button type="button" label="Cerrar" severity="secondary" text @click="closeDialog" />
          <Button type="submit" :label="editingId ? 'Guardar' : 'Confirmar'" />
        </div>
      </form>
    </Dialog>

    <Dialog
      v-model:visible="mesaDialogVisible"
      :header="mesaEditId ? 'Editar mesa' : 'Nueva mesa'"
      modal
      :style="{ width: 'min(420px, 95vw)' }"
    >
      <form class="product-form" @submit.prevent="saveMesa">
        <Message v-if="mesaError" severity="error" :closable="true" @close="mesaError = null">{{
          mesaError
        }}</Message>
        <label for="numeroMesa">Número</label>
        <InputNumber id="numeroMesa" v-model="mesaForm.numero" :min="1" show-buttons />
        <label for="capacidadMesa">Capacidad</label>
        <InputNumber id="capacidadMesa" v-model="mesaForm.capacidad" :min="1" show-buttons />
        <label for="ubicacionMesa">Ubicación</label>
        <input id="ubicacionMesa" v-model="mesaForm.ubicacion" maxlength="100" class="caja-fecha-input" />
        <label for="ambienteMesa">Ambiente</label>
        <Select
          id="ambienteMesa"
          v-model="mesaForm.ambienteId"
          :options="ambienteOptions"
          option-label="label"
          option-value="value"
          placeholder="Elegí el ambiente."
          class="w-full"
        />
        <p v-if="isAdmin && mesas.length" class="hint">
          Para corregir una mesa, elegila:
          <button
            v-for="mesa in mesas"
            :key="mesa.id"
            type="button"
            class="back-link"
            @click="openMesa(mesa)"
          >
            {{ mesa.numero }}{{ mesa.ambienteNombre ? ` · ${mesa.ambienteNombre}` : '' }}
          </button>
        </p>
        <div class="form-actions">
          <Button type="button" label="Cerrar" severity="secondary" text @click="mesaDialogVisible = false" />
          <Button type="submit" :label="mesaEditId ? 'Guardar' : 'Agregar'" />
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
