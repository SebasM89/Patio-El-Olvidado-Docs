<script setup lang="ts">
import { onMounted, reactive, ref } from 'vue'
import { authService } from '../services/authService'
import { useAuthStore } from '../stores/auth'
import type { PerfilCliente } from '../types/auth'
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

function applyPerfil(data: PerfilCliente) {
  perfil.value = data
  form.nombre = data.nombre
  form.email = data.email
  form.telefono = data.telefono ?? ''
  form.passwordActual = ''
  form.passwordNueva = ''
}

async function load() {
  loading.value = true
  error.value = null
  try {
    const { data } = await authService.getMe()
    applyPerfil(data)
  } catch (e: unknown) {
    error.value =
      (e as { response?: { data?: { message?: string } } })?.response?.data?.message ??
      'No se pudo cargar tu perfil.'
  } finally {
    loading.value = false
  }
}

async function save() {
  if (!perfil.value) return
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
    error.value =
      (e as { response?: { data?: { message?: string } } })?.response?.data?.message ??
      'No se pudo guardar el perfil.'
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
        <InputText id="nombre" v-model="form.nombre" class="w-full" required />

        <label for="email">Email</label>
        <InputText
          id="email"
          v-model="form.email"
          type="email"
          class="w-full"
          :disabled="!perfil.puedeCambiarEmail"
          required
        />
        <p v-if="!perfil.puedeCambiarEmail" class="perfil-hint">
          El email de una cuenta Google no se puede cambiar.
        </p>

        <template v-if="perfil.tieneFicha">
          <label for="telefono">Teléfono</label>
          <InputText id="telefono" v-model="form.telefono" class="w-full" required />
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
            class="w-full"
            autocomplete="current-password"
          />

          <label for="passwordNueva">Nueva contraseña</label>
          <Password
            id="passwordNueva"
            v-model="form.passwordNueva"
            :feedback="false"
            toggle-mask
            input-class="w-full"
            class="w-full"
            autocomplete="new-password"
          />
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
