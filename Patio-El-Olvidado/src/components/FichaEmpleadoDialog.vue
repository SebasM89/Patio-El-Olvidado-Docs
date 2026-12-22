<script setup lang="ts">
import { computed, onUnmounted, reactive, ref, watch } from 'vue'
import { empleadoService } from '../services/empleadoService'
import type { Usuario } from '../types/usuario'
import type {
  Empleado,
  EmpleadoPayload,
  Fichaje,
  Liquidacion,
  LiquidacionPreview,
  PuestoCatalogo,
} from '../types/empleado'
import { formatFechaHora, hoyIso, inicioMesIso } from '../utils/fechaHora'
import Button from 'primevue/button'
import InputText from 'primevue/inputtext'
import InputNumber from 'primevue/inputnumber'
import Checkbox from 'primevue/checkbox'
import Dialog from 'primevue/dialog'
import Message from 'primevue/message'
import TablaListado from './TablaListado.vue'
import Column from 'primevue/column'
import Tag from 'primevue/tag'
import Select from 'primevue/select'

const props = withDefaults(
  defineProps<{
    visible: boolean
    empleado: Empleado | null
    usuario: Usuario | null
    puestos: PuestoCatalogo[]
    embedded?: boolean
  }>(),
  { embedded: false },
)

const emit = defineEmits<{
  'update:visible': [value: boolean]
  saved: []
  changed: []
}>()

const ficha = ref<Empleado | null>(null)
const fichajes = ref<Fichaje[]>([])
const liquidaciones = ref<Liquidacion[]>([])
const preview = ref<LiquidacionPreview | null>(null)
const loading = ref(false)
const saving = ref(false)
const acting = ref(false)
const cargaSaving = ref(false)
const error = ref<string | null>(null)
const success = ref<string | null>(null)
const puestoLegadoVacio = ref(false)

const form = reactive({
  nombre: '',
  puestoId: null as number | null,
  telefono: '',
  tarifaHora: 2500 as number | null,
  activo: true,
})

const periodo = reactive({
  desde: inicioMesIso(),
  hasta: hoyIso(),
})

const cargaForm = reactive({
  fecha: hoyUtc(),
  horas: null as number | null,
})

const dialogVisible = computed({
  get: () => props.visible,
  set: (value: boolean) => emit('update:visible', value),
})

const hayCuenta = computed(() => Boolean(props.usuario || ficha.value?.usuarioId))
const mostrarNombre = computed(() => !props.usuario && !ficha.value?.usuarioId)
const periodoAviso = computed(() => {
  if (!periodo.desde || !periodo.hasta) return 'Completá ambas fechas.'
  if (periodo.hasta < periodo.desde) return 'PeriodoHasta debe ser mayor o igual a PeriodoDesde.'
  return null
})
const periodoValido = computed(() => periodoAviso.value == null)
const fichajesFicha = computed(() => fichajes.value.slice(0, 15))
const fichajesTodosHref = computed(() =>
  ficha.value ? `/usuarios/empleados/${ficha.value.id}/fichajes` : '',
)
const liquidacionesFicha = computed(() => liquidaciones.value.slice(0, 3))
const liquidacionesTodosHref = computed(() =>
  ficha.value ? `/usuarios/empleados/${ficha.value.id}/liquidaciones` : '',
)

const title = computed(() => {
  if (props.usuario) return `Ficha — ${props.usuario.nombre}`
  if (ficha.value) return `Ficha — ${ficha.value.nombre}`
  return 'Ficha'
})

function money(n: number) {
  return Number(n).toLocaleString('es-AR', { style: 'currency', currency: 'ARS' })
}

function hours(n: number | null | undefined) {
  if (n == null) return '—'
  return Number(n).toLocaleString('es-AR', { maximumFractionDigits: 4 })
}

function hoyUtc() {
  return new Date().toISOString().slice(0, 10)
}

function formatFechaHoraLocal(value: string | null) {
  return formatFechaHora(value)
}

function formatFechaCivil(value: string) {
  if (!value) return '—'
  const [y, m, d] = value.slice(0, 10).split('-').map(Number)
  if (!y || !m || !d) return value
  return new Date(y, m - 1, d).toLocaleDateString('es-AR')
}

function esManual(f: Fichaje) {
  return f.tipo === 'Manual'
}

function apiError(e: unknown, fallback: string) {
  const data = (e as { response?: { data?: { message?: string; errors?: { errorMessage?: string }[] } } })
    ?.response?.data
  return data?.errors?.[0]?.errorMessage ?? data?.message ?? fallback
}

function estadoSeverity(estado: string) {
  if (estado === 'Activo') return 'success'
  if (estado === 'Inactivo') return 'danger'
  return 'warn'
}

function fillForm(e: Empleado) {
  puestoLegadoVacio.value = e.puestoId == null
  form.nombre = e.nombre
  form.puestoId = e.puestoId
  form.telefono = e.telefono ?? ''
  form.tarifaHora = e.tarifaHora
  form.activo = e.activo
}

function periodoPorDefecto() {
  periodo.desde = inicioMesIso()
  periodo.hasta = hoyIso()
}

let previewSeq = 0
let previewTimer: ReturnType<typeof setTimeout> | null = null
let skipPeriodoWatch = false

function invalidarPreview() {
  previewSeq += 1
  preview.value = null
}

async function loadDetalle() {
  if (!ficha.value) return
  loading.value = true
  try {
    const [emp, f, l] = await Promise.all([
      empleadoService.getById(ficha.value.id),
      empleadoService.listFichajes(ficha.value.id),
      empleadoService.listLiquidaciones(ficha.value.id),
    ])
    ficha.value = emp.data
    fillForm(emp.data)
    fichajes.value = f.data
    liquidaciones.value = l.data
    await refreshPreview()
  } catch (e: unknown) {
    error.value = apiError(e, 'No se pudo cargar la ficha.')
  } finally {
    loading.value = false
  }
}

async function refreshPreview() {
  if (!ficha.value) return
  if (!periodoValido.value) {
    invalidarPreview()
    return
  }
  const seq = ++previewSeq
  const empleadoId = ficha.value.id
  const desde = periodo.desde
  const hasta = periodo.hasta
  try {
    const { data } = await empleadoService.previewLiquidacion(empleadoId, desde, hasta)
    if (seq !== previewSeq) return
    preview.value = data
  } catch (e: unknown) {
    if (seq !== previewSeq) return
    preview.value = null
    error.value = apiError(e, 'No se pudo calcular la liquidación.')
  }
}

function schedulePreview() {
  if (skipPeriodoWatch) return
  if (previewTimer) clearTimeout(previewTimer)
  previewTimer = setTimeout(() => {
    previewTimer = null
    void refreshPreview()
  }, 300)
}

async function save() {
  if (!ficha.value || saving.value) return
  error.value = null
  success.value = null
  const nombre = hayCuenta.value && props.usuario
    ? props.usuario.nombre.trim()
    : form.nombre.trim()
  if (!nombre) {
    error.value = 'El nombre es obligatorio.'
    return
  }
  if (!puestoLegadoVacio.value && form.puestoId == null) {
    error.value = 'El puesto es obligatorio.'
    return
  }
  if (form.tarifaHora == null || Number(form.tarifaHora) <= 0) {
    error.value = 'La tarifa por hora debe ser mayor a 0.'
    return
  }
  const payload: EmpleadoPayload = {
    nombre,
    puestoId: form.puestoId || null,
    telefono: form.telefono.trim() || null,
    tarifaHora: Number(form.tarifaHora),
    usuarioId: ficha.value.usuarioId ?? null,
    activo: form.activo,
  }
  saving.value = true
  try {
    const { data } = await empleadoService.update(ficha.value.id, payload)
    ficha.value = data
    fillForm(data)
    success.value = 'Ficha actualizada.'
    await refreshPreview()
    emit('saved')
  } catch (e: unknown) {
    error.value = apiError(e, 'No se pudo guardar la ficha.')
  } finally {
    saving.value = false
  }
}

async function fichar(accion: 'entrada' | 'salida') {
  if (!ficha.value) return
  error.value = null
  success.value = null
  acting.value = true
  try {
    if (accion === 'entrada') {
      await empleadoService.entrada(ficha.value.id)
      success.value = 'Entrada registrada (asistida).'
    } else {
      await empleadoService.salida(ficha.value.id)
      success.value = 'Salida registrada (asistida).'
    }
    await loadDetalle()
    emit('changed')
  } catch (e: unknown) {
    error.value = apiError(e, 'No se pudo registrar el fichaje.')
  } finally {
    acting.value = false
  }
}

async function guardarCargaHoras() {
  if (!ficha.value) return
  error.value = null
  success.value = null
  const horas = Number(cargaForm.horas)
  if (!cargaForm.fecha) {
    error.value = 'La fecha es obligatoria.'
    return
  }
  if (!Number.isFinite(horas) || horas <= 0 || horas > 24) {
    error.value = 'Las horas deben ser mayores a 0 y hasta 24.'
    return
  }
  cargaSaving.value = true
  try {
    await empleadoService.cargarHorasManual(ficha.value.id, {
      fecha: cargaForm.fecha,
      horas,
    })
    success.value = 'Horas cargadas.'
    cargaForm.horas = null
    await loadDetalle()
    emit('changed')
  } catch (e: unknown) {
    error.value = apiError(e, 'No se pudieron cargar las horas.')
  } finally {
    cargaSaving.value = false
  }
}

async function generarLiquidacion() {
  if (!ficha.value) return
  error.value = null
  success.value = null
  if (!periodoValido.value) {
    error.value = periodoAviso.value
    return
  }
  try {
    await empleadoService.generarLiquidacion(ficha.value.id, {
      periodoDesde: periodo.desde,
      periodoHasta: periodo.hasta,
    })
    success.value = 'Liquidación generada.'
    await loadDetalle()
    emit('changed')
  } catch (e: unknown) {
    error.value = apiError(e, 'No se pudo generar la liquidación.')
  }
}

function cancelar() {
  if (ficha.value) fillForm(ficha.value)
  else if (props.empleado) fillForm(props.empleado)
  error.value = null
  success.value = null
  dialogVisible.value = false
}

watch(
  [() => props.visible, () => props.empleado?.id],
  async ([visible, id]) => {
    if (!visible || !id || !props.empleado) {
      invalidarPreview()
      return
    }
    error.value = null
    success.value = null
    ficha.value = props.empleado
    fillForm(props.empleado)
    fichajes.value = []
    liquidaciones.value = []
    preview.value = null
    cargaForm.fecha = hoyUtc()
    cargaForm.horas = null
    skipPeriodoWatch = true
    periodoPorDefecto()
    skipPeriodoWatch = false
    await loadDetalle()
  },
  { immediate: true },
)

watch(
  () => [periodo.desde, periodo.hasta] as const,
  () => {
    if (!props.visible || !ficha.value) return
    if (!periodoValido.value) {
      if (previewTimer) {
        clearTimeout(previewTimer)
        previewTimer = null
      }
      invalidarPreview()
      return
    }
    schedulePreview()
  },
)

onUnmounted(() => {
  if (previewTimer) clearTimeout(previewTimer)
  invalidarPreview()
})
</script>

<template>
  <component
    :is="embedded ? 'div' : Dialog"
    v-bind="
      embedded
        ? { class: 'ficha-dialog ficha-personal-embebida' }
        : {
            visible: dialogVisible,
            header: title,
            modal: true,
            style: { width: 'min(920px, 96vw)' },
            'onUpdate:visible': (value: boolean) => {
              dialogVisible = value
            },
          }
    "
  >
    <div :class="embedded ? undefined : 'ficha-dialog'">
      <Message v-if="error" severity="error" :closable="true" @close="error = null">{{ error }}</Message>
      <Message v-if="success" severity="success" :closable="true" @close="success = null">{{
        success
      }}</Message>

      <section v-if="usuario && !embedded" class="ficha-cuenta">
        <h3>Cuenta</h3>
        <p class="ficha-cuenta-datos">
          <span>{{ usuario.nombre }}</span>
          <span>·</span>
          <span>{{ usuario.email }}</span>
          <Tag :value="usuario.rolNombre" />
          <Tag :value="usuario.estado" :severity="estadoSeverity(usuario.estado)" />
        </p>
      </section>
      <section class="ficha-bloque ficha-bloque-personal">
      <h3>Personal</h3>

      <form class="product-form" @submit.prevent="save">
        <template v-if="mostrarNombre">
          <label for="fichaNombre">Nombre</label>
          <InputText id="fichaNombre" v-model="form.nombre" class="w-full" required maxlength="100" />
        </template>

        <label for="fichaPuestoId">Puesto</label>
        <Select
          id="fichaPuestoId"
          v-model="form.puestoId"
          :options="puestos"
          option-label="nombre"
          option-value="id"
          placeholder="Elegí un puesto"
          class="w-full"
          :show-clear="puestoLegadoVacio"
        />
        <p v-if="puestoLegadoVacio" class="hint">
          Esta ficha legado no tenía puesto. Podés dejarlo vacío o asignar uno.
        </p>

        <label for="fichaTelefono">Teléfono (opcional)</label>
        <InputText id="fichaTelefono" v-model="form.telefono" class="w-full" maxlength="30" />

        <label for="fichaTarifa">Tarifa por hora</label>
        <InputNumber
          id="fichaTarifa"
          v-model="form.tarifaHora"
          mode="currency"
          currency="ARS"
          locale="es-AR"
          class="w-full"
          :min="0.01"
        />
        <p class="hint hint-inline">Esta tarifa se usa al liquidar: horas × tarifa. El cálculo usa la tarifa guardada.</p>

        <div class="check-row">
          <Checkbox id="fichaActivo" v-model="form.activo" binary />
          <label for="fichaActivo">Activo</label>
        </div>
        <p class="hint">Desmarcá Activo para dar de baja la ficha. Marcálo para reactivarla.</p>

        <div class="form-actions ficha-emp-actions">
          <Button type="submit" label="Guardar ficha" :loading="saving" />
        </div>
      </form>
      </section>

      <section class="ficha-bloque ficha-bloque-carga carga-box">
        <h3>Carga manual de horas</h3>
        <div class="detalle-actions">
          <Button
            label="Entrada asistida"
            icon="pi pi-sign-in"
            :loading="acting || loading"
            @click="fichar('entrada')"
          />
          <Button
            label="Salida asistida"
            icon="pi pi-sign-out"
            severity="secondary"
            :loading="acting || loading"
            @click="fichar('salida')"
          />
        </div>
        <form class="ficha-inline-filters carga-filters" @submit.prevent="guardarCargaHoras">
          <div class="filter-field">
            <label for="fichaCargaFecha">Fecha</label>
            <InputText id="fichaCargaFecha" v-model="cargaForm.fecha" type="date" class="w-full" required />
          </div>
          <div class="filter-field">
            <label for="fichaCargaHoras">Horas</label>
            <InputNumber
              id="fichaCargaHoras"
              v-model="cargaForm.horas"
              class="w-full"
              :min="0.0001"
              :max="24"
              :min-fraction-digits="0"
              :max-fraction-digits="4"
              :use-grouping="false"
            />
          </div>
          <div class="filter-actions">
            <Button type="submit" label="Cargar horas" :loading="cargaSaving" />
          </div>
        </form>
        <p class="hint hint-inline">Mayor a 0 y hasta 24. Si hay un fichaje abierto, cerrá la salida antes.</p>
      </section>

      <section class="ficha-bloque ficha-bloque-liq liq-box">
        <h3>Liquidación</h3>
        <div class="ficha-inline-filters liq-filters">
          <div class="filter-field">
            <label for="fichaDesde">Desde</label>
            <InputText id="fichaDesde" v-model="periodo.desde" type="date" class="w-full" />
          </div>
          <div class="filter-field">
            <label for="fichaHasta">Hasta</label>
            <InputText id="fichaHasta" v-model="periodo.hasta" type="date" class="w-full" />
          </div>
          <div class="filter-actions">
            <Button label="Generar" severity="success" @click="generarLiquidacion" />
          </div>
        </div>
        <p v-if="periodoAviso" class="hint hint-inline">{{ periodoAviso }}</p>
        <div class="liq-totales">
          <article>
            <span>Horas</span>
            <strong>{{ preview ? hours(preview.horas) : '—' }}</strong>
          </article>
          <article>
            <span>Tarifa</span>
            <strong>{{ preview ? money(preview.tarifaHora) : '—' }}</strong>
          </article>
          <article>
            <span>Monto</span>
            <strong>{{ preview ? money(preview.monto) : '—' }}</strong>
          </article>
        </div>
      </section>

      <section class="ficha-bloque ficha-bloque-fichajes">
      <div class="fichajes-header">
        <h3>Fichajes</h3>
        <a
          v-if="fichajesTodosHref"
          :href="fichajesTodosHref"
          target="_blank"
          rel="noopener"
          class="back-link"
        >
          Ver todos
        </a>
      </div>
      <TablaListado :value="fichajesFicha" :loading="loading" data-key="id" table-class="" :rows="15">
        <Column header="Entrada">
          <template #body="{ data }">
            {{ esManual(data) ? 'Carga manual' : formatFechaHoraLocal(data.entradaUtc) }}
          </template>
        </Column>
        <Column header="Salida">
          <template #body="{ data }">
            <template v-if="esManual(data)">
              {{ formatFechaCivil(data.entradaUtc) }} · {{ hours(data.horas) }} h
            </template>
            <template v-else>
              {{ data.salidaUtc ? formatFechaHoraLocal(data.salidaUtc) : 'Abierto' }}
            </template>
          </template>
        </Column>
        <Column header="Horas">
          <template #body="{ data }">{{ hours(data.horas) }}</template>
        </Column>
        <template #empty>Sin fichajes.</template>
      </TablaListado>
      </section>

      <section class="ficha-bloque ficha-bloque-liquidaciones">
      <div class="fichajes-header">
        <h3>Liquidaciones</h3>
        <a
          v-if="liquidacionesTodosHref"
          :href="liquidacionesTodosHref"
          target="_blank"
          rel="noopener"
          class="back-link"
        >
          Ver todos
        </a>
      </div>
      <TablaListado :value="liquidacionesFicha" :loading="loading" data-key="id" table-class="">
        <Column header="Período">
          <template #body="{ data }">{{ data.periodoDesde }} → {{ data.periodoHasta }}</template>
        </Column>
        <Column header="Horas">
          <template #body="{ data }">{{ hours(data.horas) }}</template>
        </Column>
        <Column header="Monto">
          <template #body="{ data }">{{ money(data.monto) }}</template>
        </Column>
        <Column header="Generada">
          <template #body="{ data }">{{ formatFechaHoraLocal(data.generadaEnUtc) }}</template>
        </Column>
        <template #empty>Sin liquidaciones.</template>
      </TablaListado>
      </section>

      <div v-if="!embedded" class="form-actions ficha-emp-actions">
        <Button type="button" label="Cancelar" severity="secondary" class="btn-cancelar" @click="cancelar" />
      </div>
    </div>
  </component>
</template>

<style scoped>
.ficha-dialog,
.ficha-personal-embebida {
  display: flex;
  flex-direction: column;
  gap: 0.85rem;
}
.ficha-personal-embebida {
  padding-top: 0.15rem;
}
.ficha-bloque {
  display: flex;
  flex-direction: column;
  gap: 0.7rem;
  padding: 0.95rem 1rem 1.05rem;
  border: 1px solid #d8c0a0;
  border-radius: 12px;
  background: #fff8ef;
}
.ficha-bloque-personal {
  border-left: 7px solid #65704b;
  background: #f4efe4;
}
.ficha-bloque-carga {
  border-left: 7px solid #c6a16a;
  background: #fff8ef;
}
.ficha-bloque-liq {
  border-left: 7px solid #27382d;
  background: #f7efe3;
}
.ficha-bloque-fichajes {
  border-left: 7px solid #a99b72;
  background: #fff8ef;
}
.fichajes-header {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 0.75rem;
}
.fichajes-header .back-link {
  min-height: 2.25rem;
}
.ficha-bloque-liquidaciones {
  margin-top: 0.55rem;
  border-left: 7px solid #27382d;
  border-top: 3px solid #27382d;
  background: #f5efe2;
}
.ficha-cuenta h3,
.carga-box h3,
.liq-box h3,
h3 {
  margin: 0;
  font-size: 1.05rem;
}
.ficha-cuenta-datos {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: 0.4rem;
  margin: 0;
}
.detalle-actions {
  display: grid;
  grid-template-columns: 1fr 1fr;
  gap: 0.65rem;
}
.detalle-actions :deep(.p-button) {
  width: 100%;
  justify-content: center;
}
.liq-box,
.carga-box {
  padding: 0.95rem 1rem 1.05rem;
}
.ficha-inline-filters.carga-filters,
.ficha-inline-filters.liq-filters {
  display: grid;
  grid-template-columns: minmax(0, 1fr) minmax(0, 1fr) auto;
  align-items: end;
  gap: 0.65rem;
  margin: 0;
}
.ficha-inline-filters.carga-filters .filter-field,
.ficha-inline-filters.liq-filters .filter-field {
  flex: none;
  min-width: 0;
}
.ficha-inline-filters.carga-filters .filter-actions,
.ficha-inline-filters.liq-filters .filter-actions {
  display: flex;
  align-items: flex-end;
}
.ficha-inline-filters.carga-filters .filter-actions :deep(.p-button),
.ficha-inline-filters.liq-filters .filter-actions :deep(.p-button) {
  min-height: 2.5rem;
  white-space: nowrap;
}
.ficha-inline-filters {
  display: flex;
  flex-wrap: wrap;
  align-items: flex-end;
  gap: 0.75rem;
  margin: 0 0 0.75rem;
}
.liq-totales {
  display: grid;
  grid-template-columns: repeat(3, minmax(0, 1fr));
  gap: 0.65rem;
}
.liq-totales article {
  display: flex;
  flex-direction: column;
  gap: 0.2rem;
  padding: 0.75rem 0.85rem;
  border: 1px solid #d8c0a0;
  border-radius: 10px;
  background: #fff8ef;
}
.liq-totales span {
  color: #3a261b;
  font-size: 0.82rem;
  font-weight: 700;
  letter-spacing: 0.03em;
  text-transform: uppercase;
}
.liq-totales strong {
  color: #27382d;
  font-size: 1.35rem;
  line-height: 1.2;
}
.hint-inline {
  margin: 0;
}
.ficha-emp-actions {
  display: grid;
  grid-template-columns: 1fr;
  justify-content: stretch;
  gap: 0.65rem;
}
.ficha-emp-actions :deep(.p-button) {
  width: 100%;
  justify-content: center;
}
@media (max-width: 700px) {
  .detalle-actions,
  .ficha-inline-filters.carga-filters,
  .ficha-inline-filters.liq-filters,
  .liq-totales {
    grid-template-columns: 1fr;
  }
}
</style>
