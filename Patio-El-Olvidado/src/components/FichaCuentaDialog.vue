<script setup lang="ts">
import { computed, nextTick, reactive, ref, watch } from 'vue'
import { usuarioService } from '../services/usuarioService'
import { proveedorService } from '../services/proveedorService'
import type { RolCatalogo, Usuario, UsuarioPayload } from '../types/usuario'
import type { Empleado, PuestoCatalogo } from '../types/empleado'
import { formatFechaHora } from '../utils/fechaHora'
import { emailNormalizado, emailOcupado } from '../utils/unicidadContacto'
import FichaEmpleadoDialog from './FichaEmpleadoDialog.vue'
import Button from 'primevue/button'
import InputText from 'primevue/inputtext'
import InputNumber from 'primevue/inputnumber'
import Dialog from 'primevue/dialog'
import Message from 'primevue/message'
import Tag from 'primevue/tag'
import Select from 'primevue/select'

const props = defineProps<{
  visible: boolean
  usuario: Usuario | null
  empleado: Empleado | null
  roles: RolCatalogo[]
  puestos: PuestoCatalogo[]
  fichasSinUsuario: Empleado[]
}>()

const emit = defineEmits<{
  'update:visible': [value: boolean]
  saved: [usuario: Usuario]
  'ficha-saved': []
  'ficha-changed': []
  resumen: [usuario: Usuario]
}>()

const saving = ref(false)
const error = ref<string | null>(null)
const success = ref<string | null>(null)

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

const dialogVisible = computed({
  get: () => props.visible,
  set: (value: boolean) => emit('update:visible', value),
})

const title = computed(() => (props.usuario ? `Ficha — ${props.usuario.nombre}` : 'Ficha'))
const rolSeleccionado = computed(() => props.roles.find((r) => r.id === form.rolId) ?? null)
const esRolEmpleado = computed(() => rolSeleccionado.value?.nombre === 'Empleado')
const necesitaFicha = computed(() => esRolEmpleado.value && !props.empleado)
const mostrarResumen = computed(() => {
  const rol = props.usuario?.rolNombre
  return rol === 'Admin' || rol === 'Cliente'
})
const fichasOpciones = computed(() => [
  { id: null as number | null, nombre: 'Crear ficha nueva' },
  ...props.fichasSinUsuario.map((e) => ({
    id: e.id as number | null,
    nombre: `${e.nombre}${e.puesto ? ` · ${e.puesto}` : ''}`,
  })),
])
const dialogWidth = computed(() =>
  props.empleado ? 'min(920px, 96vw)' : 'min(520px, 95vw)',
)

function estadoSeverity(estado: string) {
  if (estado === 'Activo') return 'success'
  if (estado === 'Inactivo') return 'danger'
  return 'warn'
}

function formatAcceso(value: string | null) {
  return formatFechaHora(value)
}

function apiError(e: unknown, fallback: string) {
  const data = (e as { response?: { data?: { message?: string; errors?: { errorMessage?: string }[] } } })
    ?.response?.data
  return data?.errors?.[0]?.errorMessage ?? data?.message ?? fallback
}

function mensajeNombreInvalido(nombre: string) {
  const trimmed = nombre.trim()
  if (/\d/.test(trimmed)) return 'El nombre no puede incluir números.'
  const letras = [...trimmed].filter((c) => /\p{L}/u.test(c)).length
  if (letras < 4) return 'El nombre debe tener al menos 4 letras.'
  if (!/^[\p{L}]+(?:\s+[\p{L}]+)*$/u.test(trimmed)) return 'El nombre solo puede tener letras.'
  return null
}

function fillForm(u: Usuario) {
  form.nombre = u.nombre
  form.email = u.email
  form.password = ''
  form.rolId = u.rolId
  form.puestoId = props.puestos[0]?.id ?? null
  form.tarifaHora = 2500
  form.telefono = ''
  form.empleadoId = null
}

async function saveCuenta() {
  if (!props.usuario || form.rolId == null || saving.value) return
  error.value = null
  success.value = null
  const nombreError = mensajeNombreInvalido(form.nombre)
  if (nombreError) {
    error.value = nombreError
    return
  }
  if (necesitaFicha.value) {
    if (form.puestoId == null) {
      error.value = 'El puesto es obligatorio.'
      return
    }
    if (form.tarifaHora == null || Number(form.tarifaHora) <= 0) {
      error.value = 'La tarifa por hora debe ser mayor a 0.'
      return
    }
  }
  saving.value = true
  try {
    const mismoEmail =
      emailNormalizado(form.email) === emailNormalizado(props.usuario.email)
    if (!mismoEmail) {
      try {
        const [{ data: cuentas }, { data: catalogo }] = await Promise.all([
          usuarioService.list(),
          proveedorService.list(),
        ])
        const ocupados = [
          ...cuentas.filter((u) => u.id !== props.usuario!.id).map((u) => u.email),
          ...catalogo.map((p) => p.email),
        ]
        if (emailOcupado(form.email, ocupados)) {
          error.value = 'Ese email ya está cargado en el sistema.'
          return
        }
      } catch {
        // La API sigue siendo la fuente de verdad si no se puede consultar el listado.
      }
    }
    const payload: UsuarioPayload = {
      nombre: form.nombre.trim(),
      email: form.email.trim(),
      rolId: form.rolId,
    }
    if (form.password.trim()) {
      payload.password = form.password
    }
    if (necesitaFicha.value) {
      payload.puestoId = form.puestoId
      payload.tarifaHora = Number(form.tarifaHora)
      payload.telefono = form.telefono.trim() || null
      payload.empleadoId = form.empleadoId
    }
    const { data } = await usuarioService.update(props.usuario.id, payload)
    fillForm(data)
    success.value = 'Cuenta actualizada.'
    emit('saved', data)
  } catch (e: unknown) {
    error.value = apiError(e, 'No se pudo guardar la cuenta.')
    await nextTick()
    document.querySelector('.ficha-cuenta-dialog .p-message')?.scrollIntoView({ block: 'nearest' })
  } finally {
    saving.value = false
  }
}

function abrirResumen() {
  if (!props.usuario || !mostrarResumen.value) return
  emit('resumen', props.usuario)
}

function cancelar() {
  if (props.usuario) fillForm(props.usuario)
  error.value = null
  success.value = null
  dialogVisible.value = false
}

watch(
  [() => props.visible, () => props.usuario?.id],
  ([visible]) => {
    if (!visible || !props.usuario) return
    error.value = null
    success.value = null
    fillForm(props.usuario)
  },
  { immediate: true },
)

watch(
  () => props.usuario,
  (u) => {
    if (!props.visible || !u) return
    form.nombre = u.nombre
    form.email = u.email
    form.rolId = u.rolId
  },
)
</script>

<template>
  <Dialog
    v-model:visible="dialogVisible"
    :header="title"
    modal
    :style="{ width: dialogWidth }"
    class="ficha-cuenta-dialog"
  >
    <div class="ficha-dialog">
      <Message v-if="error" severity="error" :closable="true" @close="error = null">{{ error }}</Message>
      <Message v-if="success" severity="success" :closable="true" @close="success = null">{{
        success
      }}</Message>

      <form v-if="usuario" id="fichaCuentaForm" class="product-form ficha-bloque ficha-bloque-cuenta" @submit.prevent="saveCuenta">
        <h3>Datos de cuenta</h3>

        <label for="fichaCuentaNombre">Nombre</label>
        <InputText id="fichaCuentaNombre" v-model="form.nombre" class="w-full" required maxlength="100" />
        <p class="hint">Mínimo 4 letras, sin números.</p>

        <label for="fichaCuentaEmail">Email</label>
        <InputText
          id="fichaCuentaEmail"
          v-model="form.email"
          type="email"
          class="w-full"
          required
          maxlength="150"
        />

        <label for="fichaCuentaPassword">Contraseña (opcional)</label>
        <InputText
          id="fichaCuentaPassword"
          v-model="form.password"
          type="password"
          class="w-full"
          minlength="8"
          autocomplete="new-password"
        />
        <p class="hint">Vacía conserva la actual. Mínimo 8 caracteres.</p>

        <label for="fichaCuentaRol">Rol</label>
        <Select
          id="fichaCuentaRol"
          v-model="form.rolId"
          :options="roles"
          option-label="nombre"
          option-value="id"
          placeholder="Elegí un rol"
          class="w-full"
        />
        <p class="hint">Si pasa a Empleado, la ficha se crea o vincula acá.</p>

        <p class="ficha-readonly">
          <span>Estado</span>
          <Tag :value="usuario.estado" :severity="estadoSeverity(usuario.estado)" />
          <span>· Último acceso: {{ formatAcceso(usuario.ultimoAcceso) }}</span>
        </p>

        <template v-if="necesitaFicha">
          <label for="fichaCuentaPuestoId">Puesto</label>
          <Select
            id="fichaCuentaPuestoId"
            v-model="form.puestoId"
            :options="puestos"
            option-label="nombre"
            option-value="id"
            placeholder="Elegí un puesto"
            class="w-full"
          />

          <label for="fichaCuentaTarifa">Tarifa por hora</label>
          <InputNumber
            id="fichaCuentaTarifa"
            v-model="form.tarifaHora"
            mode="currency"
            currency="ARS"
            locale="es-AR"
            class="w-full"
            :min="0.01"
          />
          <p class="hint">Obligatoria. Sugerida: 2500.</p>

          <label for="fichaCuentaTelefono">Teléfono (opcional)</label>
          <InputText id="fichaCuentaTelefono" v-model="form.telefono" class="w-full" maxlength="30" />

          <label for="fichaCuentaEmpleadoId">Ficha existente (opcional)</label>
          <Select
            id="fichaCuentaEmpleadoId"
            v-model="form.empleadoId"
            :options="fichasOpciones"
            option-label="nombre"
            option-value="id"
            placeholder="Crear ficha nueva"
            class="w-full"
            show-clear
          />
          <p class="hint">Si elegís una ficha libre, se vincula con sus horas.</p>
        </template>
        <p v-else-if="empleado" class="hint">Puesto, tarifa y horas se editan abajo.</p>
      </form>

      <FichaEmpleadoDialog
        v-if="empleado"
        embedded
        :visible="visible"
        :empleado="empleado"
        :usuario="usuario"
        :puestos="puestos"
        @saved="emit('ficha-saved')"
        @changed="emit('ficha-changed')"
      />

      <div class="form-actions ficha-cuenta-actions" :class="{ 'con-resumen': mostrarResumen }">
        <Button
          v-if="mostrarResumen"
          type="button"
          label="Resumen"
          icon="pi pi-chart-bar"
          severity="secondary"
          @click="abrirResumen"
        />
        <Button
          type="submit"
          form="fichaCuentaForm"
          label="Guardar cuenta"
          :loading="saving"
          :disabled="form.rolId == null"
        />
        <Button type="button" label="Cancelar" severity="secondary" class="btn-cancelar" @click="cancelar" />
      </div>
    </div>
  </Dialog>
</template>

<style scoped>
.ficha-dialog {
  display: flex;
  flex-direction: column;
  gap: 0.85rem;
}
.ficha-dialog h3 {
  margin: 0.15rem 0 0.25rem;
  font-size: 1rem;
}
.ficha-readonly {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: 0.4rem;
  margin: 0.25rem 0 0;
  color: #57534e;
  font-size: 0.9rem;
}
.hint {
  margin: 0;
}
.ficha-cuenta-actions {
  display: grid;
  grid-template-columns: 1fr 1fr;
  justify-content: stretch;
  gap: 0.65rem;
}
.ficha-cuenta-actions.con-resumen {
  grid-template-columns: 1fr 1fr 1fr;
}
.ficha-cuenta-actions :deep(.p-button) {
  width: 100%;
  justify-content: center;
}
@media (max-width: 520px) {
  .ficha-cuenta-actions.con-resumen {
    grid-template-columns: 1fr 1fr;
  }
  .ficha-cuenta-actions.con-resumen :deep(.p-button:first-child) {
    grid-column: 1 / -1;
  }
}
</style>
