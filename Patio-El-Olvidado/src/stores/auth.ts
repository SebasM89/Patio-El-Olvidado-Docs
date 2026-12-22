import { defineStore } from 'pinia'
import { computed, ref } from 'vue'
import { authService } from '../services/authService'
import type { GoogleLoginPayload, LoginPayload, UsuarioAuth } from '../types/auth'

const ACCESS_KEY = 'peo_access_token'
const REFRESH_KEY = 'peo_refresh_token'
const USER_KEY = 'peo_user'

function loginErrorMessage(error: unknown, fallback: string): string {
  const response = (error as { response?: { data?: { message?: string } } })?.response
  if (response?.data?.message) return response.data.message
  if (!response) return 'No se pudo contactar al servidor. Recargá la página e intentá de nuevo.'
  return fallback
}

function loadUser(): UsuarioAuth | null {
  const raw = localStorage.getItem(USER_KEY)
  if (!raw) return null
  try {
    return JSON.parse(raw) as UsuarioAuth
  } catch {
    return null
  }
}

export const useAuthStore = defineStore('auth', () => {
  const accessToken = ref<string | null>(localStorage.getItem(ACCESS_KEY))
  const refreshToken = ref<string | null>(localStorage.getItem(REFRESH_KEY))
  const usuario = ref<UsuarioAuth | null>(loadUser())
  const loading = ref(false)
  const error = ref<string | null>(null)

  const isAuthenticated = computed(() => !!accessToken.value && !!usuario.value)
  const rol = computed(() => usuario.value?.rol ?? null)

  function persistSession(access: string, refresh: string, user: UsuarioAuth) {
    accessToken.value = access
    refreshToken.value = refresh
    usuario.value = user
    localStorage.setItem(ACCESS_KEY, access)
    localStorage.setItem(REFRESH_KEY, refresh)
    localStorage.setItem(USER_KEY, JSON.stringify(user))
  }

  function clearSession() {
    accessToken.value = null
    refreshToken.value = null
    usuario.value = null
    localStorage.removeItem(ACCESS_KEY)
    localStorage.removeItem(REFRESH_KEY)
    localStorage.removeItem(USER_KEY)
  }

  function applyAuthResponse(data: {
    accessToken: string
    refreshToken: string
    usuario: UsuarioAuth
  }) {
    persistSession(data.accessToken, data.refreshToken, {
      id: data.usuario.id,
      nombre: data.usuario.nombre,
      email: data.usuario.email,
      rol: data.usuario.rol,
    })
  }

  async function login(payload: LoginPayload) {
    loading.value = true
    error.value = null
    try {
      const { data } = await authService.login(payload)
      applyAuthResponse(data)
    } catch (e: unknown) {
      clearSession()
      error.value = loginErrorMessage(e, 'No se pudo iniciar sesión.')
      throw e
    } finally {
      loading.value = false
    }
  }

  async function loginWithGoogle(payload: GoogleLoginPayload) {
    loading.value = true
    error.value = null
    try {
      const { data } = await authService.loginWithGoogle(payload)
      applyAuthResponse(data)
    } catch (e: unknown) {
      clearSession()
      error.value = loginErrorMessage(e, 'No se pudo iniciar sesión con Google.')
      throw e
    } finally {
      loading.value = false
    }
  }

  async function refreshSession() {
    if (!refreshToken.value) throw new Error('Sin refresh token')
    const { data } = await authService.refresh({ refreshToken: refreshToken.value })
    persistSession(data.accessToken, data.refreshToken, {
      id: data.usuario.id,
      nombre: data.usuario.nombre,
      email: data.usuario.email,
      rol: data.usuario.rol,
    })
  }

  function updateLocalUser(partial: { nombre?: string; email?: string }) {
    if (!usuario.value) return
    usuario.value = {
      ...usuario.value,
      nombre: partial.nombre ?? usuario.value.nombre,
      email: partial.email ?? usuario.value.email,
    }
    localStorage.setItem(USER_KEY, JSON.stringify(usuario.value))
  }

  async function logout() {
    const usuarioId = usuario.value?.id
    try {
      if (refreshToken.value) {
        await authService.logout({ refreshToken: refreshToken.value })
      }
    } finally {
      if (usuarioId) {
        const { useCarritoStore } = await import('./carrito')
        useCarritoStore().vaciarUsuario(usuarioId)
      }
      clearSession()
    }
  }

  return {
    accessToken,
    refreshToken,
    usuario,
    loading,
    error,
    isAuthenticated,
    rol,
    login,
    loginWithGoogle,
    logout,
    refreshSession,
    updateLocalUser,
    clearSession,
  }
})
