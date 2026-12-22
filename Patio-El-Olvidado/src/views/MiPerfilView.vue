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
  <div class="menu-page">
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
      <p v-if="!perfil.puedeCambiarEmail" class="hint">
        El email de una cuenta Google no se puede cambiar.
      </p>

      <template v-if="perfil.tieneFicha">
        <label for="telefono">Teléfono</label>
        <InputText id="telefono" v-model="form.telefono" class="w-full" required />
      </template>
      <p v-else class="hint">Todavía no hay ficha de cliente vinculada. El staff puede registrarla.</p>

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
        <p class="hint">Dejá la nueva contraseña vacía si no querés cambiarla. Mínimo 8 caracteres.</p>
      </template>
      <p v-else class="hint">Esta cuenta entra con Google y no tiene contraseña local.</p>

      <div class="form-actions">
        <Button type="submit" label="Guardar" :loading="saving || loading" />
      </div>
    </form>
  </div>
</template>

<style scoped>
.perfil-form {
  max-width: 420px;
}
</style>
