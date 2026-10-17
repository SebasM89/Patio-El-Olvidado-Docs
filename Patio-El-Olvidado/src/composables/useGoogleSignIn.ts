import { onMounted, onUnmounted, ref, type Ref } from 'vue'

const GIS_SCRIPT_SRC = 'https://accounts.google.com/gsi/client'
const GIS_SCRIPT_ID = 'google-gsi-client'

declare global {
  interface Window {
    google?: {
      accounts: {
        id: {
          initialize: (config: {
            client_id: string
            callback: (response: { credential: string }) => void
            auto_select?: boolean
            cancel_on_tap_outside?: boolean
          }) => void
          renderButton: (
            parent: HTMLElement,
            options: {
              theme?: string
              size?: string
              text?: string
              shape?: string
              width?: number | string
              locale?: string
            },
          ) => void
          cancel: () => void
        }
      }
    }
  }
}

function loadGisScript(): Promise<void> {
  if (window.google?.accounts?.id) return Promise.resolve()

  const existing = document.getElementById(GIS_SCRIPT_ID) as HTMLScriptElement | null
  if (existing) {
    return new Promise((resolve, reject) => {
      existing.addEventListener('load', () => resolve(), { once: true })
      existing.addEventListener('error', () => reject(new Error('No se pudo cargar Google Identity Services.')), {
        once: true,
      })
    })
  }

  return new Promise((resolve, reject) => {
    const script = document.createElement('script')
    script.id = GIS_SCRIPT_ID
    script.src = GIS_SCRIPT_SRC
    script.async = true
    script.defer = true
    script.onload = () => resolve()
    script.onerror = () => reject(new Error('No se pudo cargar Google Identity Services.'))
    document.head.appendChild(script)
  })
}

/**
 * Botón oficial GIS (Sign in with Google). One-Tap fuera de alcance.
 */
export function useGoogleSignIn(onCredential: (idToken: string) => void | Promise<void>) {
  const clientId = (import.meta.env.VITE_GOOGLE_CLIENT_ID ?? '').trim()
  const enabled = !!clientId
  const buttonHost: Ref<HTMLElement | null> = ref(null)
  const ready = ref(false)
  const loadError = ref<string | null>(null)

  onMounted(async () => {
    if (!enabled) return

    try {
      await loadGisScript()
      if (!window.google?.accounts?.id || !buttonHost.value) {
        loadError.value = 'Google Identity Services no disponible.'
        return
      }

      window.google.accounts.id.initialize({
        client_id: clientId,
        callback: (response) => {
          void onCredential(response.credential)
        },
        auto_select: false,
        cancel_on_tap_outside: true,
      })

      const width = Math.min(buttonHost.value.clientWidth || 360, 400)
      window.google.accounts.id.renderButton(buttonHost.value, {
        theme: 'outline',
        size: 'large',
        text: 'signin_with',
        shape: 'rectangular',
        width,
        locale: 'es',
      })
      ready.value = true
    } catch (e) {
      loadError.value = e instanceof Error ? e.message : 'Error al inicializar Google Sign-In.'
    }
  })

  onUnmounted(() => {
    try {
      window.google?.accounts?.id?.cancel()
    } catch {
      /* ignore */
    }
  })

  return { enabled, buttonHost, ready, loadError }
}
