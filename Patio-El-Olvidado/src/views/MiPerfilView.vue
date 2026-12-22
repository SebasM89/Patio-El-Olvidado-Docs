<script setup lang="ts">
import { onMounted, reactive, ref } from 'vue'
import { authService } from '../services/authService'
import { useAuthStore } from '../stores/auth'
import type { PerfilCliente } from '../types/auth'
import {
  apiMessage,
  mapPerfilFieldErrors,
  soloDigitosTelefono,
  type PerfilCampo,
} from '../utils/apiValidation'
import Button from 'primevue/button'
import InputText from 'primevue/inputtext'
import Password from 'primevue/password'
import Message from 'primevue/message'
import EncabezadoPagina from '../components/EncabezadoPagina.vue'

const auth = useAuthStore()
const perfil = ref<PerfilCliente | null>(null)
const loading = ref(false)
const saving = ref(false)
const error = ref<string | null>(null)
const success = ref<string | null>(null)

const form = reactive({
  nombre: '',
  email: '',
  telefono: '',
  passwordActual: '',
  passwordNueva: '',
})

const fieldErrors = reactive<Record<PerfilCampo, string | null>>({
  nombre: null,
  email: null,
  telefono: null,
  passwordActual: null,
  passwordNueva: null,
})

function clearFieldErrors() {
  for (const key of Object.keys(fieldErrors) as PerfilCampo[]) {
    fieldErrors[key] = null
  }
}

function clearFieldError(campo: PerfilCampo) {
  fieldErrors[campo] = null
}

function applyPerfil(data: PerfilCliente) {
  perfil.value = data
  form.nombre = data.nombre
  form.email = data.email
  form.telefono = soloDigitosTelefono(data.telefono ?? '')
  form.passwordActual = ''
  form.passwordNueva = ''
}

function onTelefonoInput(event: Event) {
  const el = event.target as HTMLInputElement
  form.telefono = soloDigitosTelefono(el.value)
  el.value = form.telefono
  clearFieldError('telefono')
}

function onTelefonoPaste(event: ClipboardEvent) {
  event.preventDefault()
  const pasted = event.clipboardData?.getData('text') ?? ''
  form.telefono = soloDigitosTelefono(pasted)
  clearFieldError('telefono')
}

function validateBeforeSave(): boolean {
  clearFieldErrors()
  let ok = true

  if (perfil.value?.tieneFicha) {
    const tel = form.telefono.trim()
    if (!tel) {
      fieldErrors.telefono = 'El teléfono es obligatorio.'
      ok = false
    } else if (!/^\d+$/.test(tel)) {
      fieldErrors.telefono = 'El teléfono solo puede contener números.'
      ok = false
    } else if (tel.length > 10) {
      fieldErrors.telefono = 'El teléfono no puede superar 10 dígitos.'
      ok = false
    }
  }

  if (form.passwordNueva && form.passwordNueva.length < 8) {
    fieldErrors.passwordNueva = 'La contraseña debe tener al menos 8 caracteres.'
    ok = false
  }

  return ok
}

async function load() {
  loading.value = true
  error.value = null
  clearFieldErrors()
  try {
    const { data } = await authService.getMe()
    applyPerfil(data)
  } catch (e: unknown) {
    error.value = apiMessage(e, 'No se pudo cargar tu perfil.')
  } finally {
    loading.value = false
  }
}

async function save() {
  if (!perfil.value) return
  if (!validateBeforeSave()) return

  saving.value = true
  error.value = null
  success.value = null
  try {
    const { data } = await authService.updateMe({
      nombre: form.nombre.trim(),
      email: form.email.trim(),
      telefono: perfil.value.tieneFicha ? form.telefono.trim() : null,
      passwordActual: form.passwordNueva ? form.passwordActual : null,
      passwordNueva: form.passwordNueva || null,
    })
    applyPerfil(data)
    auth.updateLocalUser({ nombre: data.nombre, email: data.email })
    success.value = 'Perfil actualizado.'
  } catch (e: unknown) {
    const mapped = mapPerfilFieldErrors(e)
    const keys = Object.keys(mapped) as PerfilCampo[]
    if (keys.length) {
      for (const campo of keys) {
        fieldErrors[campo] = mapped[campo] ?? null
      }
      return
    }
    error.value = apiMessage(e, 'No se pudo guardar el perfil.')
  } finally {
    saving.value = false
  }
}

onMounted(load)
</script>

<template>
  <div class="menu-page perfil-page">
    <EncabezadoPagina titulo="Mi perfil">
      <template #descripcion>
        <p>Datos de tu cuenta</p>
      </template>
      <RouterLink to="/dashboard" class="back-link">← Menú principal</RouterLink>
    </EncabezadoPagina>

    <Message v-if="error" severity="error" :closable="true" @close="error = null">{{ error }}</Message>
    <Message v-if="success" severity="success" :closable="true" @close="success = null">{{
      success
    }}</Message>

    <form v-if="perfil" class="product-form perfil-form" @submit.prevent="save">
      <section class="perfil-bloque">
        <h2>Cuenta</h2>
        <label for="nombre">Nombre</label>
        <InputText
          id="nombre"
          v-model="form.nombre"
          class="w-full"
          :class="{ 'perfil-input-invalid': fieldErrors.nombre }"
          required
          @input="clearFieldError('nombre')"
        />
        <p v-if="fieldErrors.nombre" class="perfil-field-error" role="alert">{{ fieldErrors.nombre }}</p>

        <label for="email">Email</label>
        <InputText
          id="email"
          v-model="form.email"
          type="email"
          class="w-full"
          :class="{ 'perfil-input-invalid': fieldErrors.email }"
          :disabled="!perfil.puedeCambiarEmail"
          required
          @input="clearFieldError('email')"
        />
        <p v-if="fieldErrors.email" class="perfil-field-error" role="alert">{{ fieldErrors.email }}</p>
        <p v-if="!perfil.puedeCambiarEmail" class="perfil-hint">
          El email de una cuenta Google no se puede cambiar.
        </p>

        <template v-if="perfil.tieneFicha">
          <label for="telefono">Teléfono</label>
          <InputText
            id="telefono"
            v-model="form.telefono"
            class="w-full"
            :class="{ 'perfil-input-invalid': fieldErrors.telefono }"
            inputmode="numeric"
            autocomplete="tel"
            maxlength="10"
            required
            @input="onTelefonoInput"
            @paste="onTelefonoPaste"
          />
          <p v-if="fieldErrors.telefono" class="perfil-field-error" role="alert">
            {{ fieldErrors.telefono }}
          </p>
          <p v-else class="perfil-hint">Solo números, hasta 10 dígitos (celular sin prefijo +54).</p>
        </template>
        <p v-else class="perfil-hint">Todavía no hay ficha de cliente vinculada. El staff puede registrarla.</p>
      </section>

      <section class="perfil-bloque">
        <h2>Contraseña</h2>
        <template v-if="perfil.puedeCambiarPassword">
          <label for="passwordActual">Contraseña actual</label>
          <Password
            id="passwordActual"
            v-model="form.passwordActual"
            :feedback="false"
            toggle-mask
            input-class="w-full"
            :class="{ 'perfil-password-invalid': fieldErrors.passwordActual }"
            class="w-full"
            autocomplete="current-password"
            @update:model-value="clearFieldError('passwordActual')"
          />
          <p v-if="fieldErrors.passwordActual" class="perfil-field-error" role="alert">
            {{ fieldErrors.passwordActual }}
          </p>

          <label for="passwordNueva">Nueva contraseña</label>
          <Password
            id="passwordNueva"
            v-model="form.passwordNueva"
            :feedback="false"
            toggle-mask
            input-class="w-full"
            :class="{ 'perfil-password-invalid': fieldErrors.passwordNueva }"
            class="w-full"
            autocomplete="new-password"
            @update:model-value="clearFieldError('passwordNueva')"
          />
          <p v-if="fieldErrors.passwordNueva" class="perfil-field-error" role="alert">
            {{ fieldErrors.passwordNueva }}
          </p>
          <p class="perfil-hint">Dejá la nueva contraseña vacía si no querés cambiarla. Mínimo 8 caracteres.</p>
        </template>
        <p v-else class="perfil-hint">Esta cuenta entra con Google y no tiene contraseña local.</p>
      </section>

      <div class="form-actions perfil-actions">
        <Button type="submit" label="Guardar" class="btn-perfil-guardar" :loading="saving || loading" />
      </div>
    </form>
  </div>
</template>

<style scoped>
.perfil-form {
  display: grid;
  grid-template-columns: 1fr 1fr;
  gap: 1rem 1.25rem;
  padding: 1.25rem 1.35rem 1.15rem;
  background: #f5efe2;
  border: 1px solid #a99b72;
  border-radius: 12px;
}

.perfil-bloque {
  display: flex;
  flex-direction: column;
  gap: 0.55rem;
  min-width: 0;
}

.perfil-bloque h2 {
  margin: 0 0 0.25rem;
  color: #27382d;
  font-size: 1.15rem;
}

.perfil-bloque label {
  color: #27382d;
}

.perfil-hint {
  margin: 0.15rem 0 0;
  color: #27382d;
  font-size: 0.95rem;
  font-weight: 600;
  line-height: 1.4;
}

.perfil-field-error {
  margin: 0.1rem 0 0;
  color: #9f1239;
  font-size: 0.92rem;
  font-weight: 700;
  line-height: 1.35;
}

.perfil-form :deep(.perfil-input-invalid.p-inputtext) {
  border-color: #be123c;
}

.perfil-form :deep(.perfil-password-invalid .p-inputtext) {
  border-color: #be123c;
}

.perfil-actions {
  grid-column: 1 / -1;
  margin-top: 0.35rem;
  padding-top: 0.85rem;
  border-top: 1px solid #d8c0a0;
}

.perfil-form :deep(.p-password),
.perfil-form :deep(.p-password-input),
.perfil-form :deep(.p-inputtext) {
  width: 100%;
}

.perfil-form :deep(.btn-perfil-guardar),
.perfil-form :deep(.btn-perfil-guardar.p-button) {
  min-width: 10rem;
  min-height: 2.6rem;
  background: #27382d;
  border-color: #27382d;
  color: #f5efe2;
}

.perfil-form :deep(.btn-perfil-guardar .p-button-label) {
  color: #f5efe2;
  font-weight: 700;
}

.perfil-form :deep(.btn-perfil-guardar:not(:disabled):hover),
.perfil-form :deep(.btn-perfil-guardar:not(:disabled):focus) {
  background: #1c2820;
  border-color: #1c2820;
  color: #f5efe2;
}

@media (max-width: 760px) {
  .perfil-form {
    grid-template-columns: 1fr;
  }

  .perfil-actions {
    justify-content: stretch;
  }

  .perfil-form :deep(.btn-perfil-guardar) {
    width: 100%;
  }
}
</style>