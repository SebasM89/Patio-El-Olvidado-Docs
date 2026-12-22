<script setup lang="ts">
import { ref } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { useAuthStore } from '../stores/auth'
import { useGoogleSignIn } from '../composables/useGoogleSignIn'
import InputText from 'primevue/inputtext'
import Password from 'primevue/password'
import Button from 'primevue/button'
import Message from 'primevue/message'
import MarcaLocal from '../components/MarcaLocal.vue'

const auth = useAuthStore()
const router = useRouter()
const route = useRoute()

const email = ref('admin@patioelolvidado.local')
const password = ref('')
const localError = ref<string | null>(null)

async function goAfterLogin() {
  const redirect = (route.query.redirect as string) || '/dashboard'
  await router.push(redirect)
}

async function onSubmit() {
  localError.value = null
  try {
    await auth.login({ email: email.value, password: password.value })
    await goAfterLogin()
  } catch {
    localError.value = auth.error ?? 'Credenciales inválidas.'
  }
}

async function onGoogleCredential(idToken: string) {
  localError.value = null
  try {
    await auth.loginWithGoogle({ idToken })
    await goAfterLogin()
  } catch {
    localError.value = auth.error ?? 'No se pudo iniciar sesión con Google.'
  }
}

const { enabled: googleEnabled, buttonHost, loadError: googleLoadError } =
  useGoogleSignIn(onGoogleCredential)

const googleConfigHint = ref<string | null>(null)

function onGoogleUnavailable() {
  googleConfigHint.value =
    'El inicio de sesión con Google está disponible, pero falta configurar el Client ID en este ambiente.'
}
</script>

<template>
  <div class="auth-page auth-split">
    <aside class="auth-historia">
      <img class="auth-historia-night" src="/fotos/Patio-noche.jpg" alt="Patio de noche con mesas y luces" />
      <div class="auth-historia-copy">
        <p>
          Bajo las luces del patio, la noche se vuelve mesa compartida: sillas al aire libre,
          charlas que se alargan y el gusto de encontrarse sin apuro. Un rincón para brindar,
          reír y dejar que el tiempo pase despacio, entre amigos, familia y el calor de una buena mesa.
        </p>
      </div>
    </aside>

    <form class="auth-form" @submit.prevent="onSubmit">
      <MarcaLocal variante="nombre" tamano="lg" />
      <h1 class="sr-only">Patio El Olvidado</h1>
      <p class="subtitle">Iniciar sesión</p>

      <label for="email">Email</label>
      <InputText id="email" v-model="email" type="email" class="w-full" autocomplete="username" />

      <label for="password">Contraseña</label>
      <Password
        id="password"
        v-model="password"
        :feedback="false"
        toggle-mask
        input-class="w-full"
        class="w-full"
        autocomplete="current-password"
      />

      <Message v-if="localError" severity="error" :closable="false">{{ localError }}</Message>

      <Button type="submit" label="Entrar" :loading="auth.loading" class="w-full" />

      <div class="auth-divider" aria-hidden="true">
        <span>o</span>
      </div>
      <div v-if="googleEnabled" ref="buttonHost" class="google-btn-host" />
      <Button
        v-else
        type="button"
        label="Continuar con Google"
        severity="secondary"
        outlined
        class="w-full"
        @click="onGoogleUnavailable"
      />
      <Message v-if="googleLoadError" severity="warn" :closable="false">{{ googleLoadError }}</Message>
      <Message v-if="googleConfigHint" severity="warn" :closable="false">{{ googleConfigHint }}</Message>

      <RouterLink class="link" to="/forgot-password">¿Olvidaste tu contraseña?</RouterLink>
    </form>
  </div>
</template>
