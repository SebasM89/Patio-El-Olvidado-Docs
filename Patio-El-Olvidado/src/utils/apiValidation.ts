export type PerfilCampo = 'nombre' | 'email' | 'telefono' | 'passwordActual' | 'passwordNueva'

const PROPERTY_MAP: Record<string, PerfilCampo> = {
  nombre: 'nombre',
  email: 'email',
  telefono: 'telefono',
  passwordactual: 'passwordActual',
  passwordnueva: 'passwordNueva',
}

type ApiErrorItem = {
  propertyName?: string
  errorMessage?: string
  PropertyName?: string
  ErrorMessage?: string
}

export function apiMessage(e: unknown, fallback: string): string {
  return (e as { response?: { data?: { message?: string } } })?.response?.data?.message ?? fallback
}

function inferCampoFromMessage(message: string): PerfilCampo | null {
  const m = message.toLowerCase()
  if (m.includes('teléfono') || m.includes('telefono')) return 'telefono'
  if (m.includes('contraseña actual')) return 'passwordActual'
  if (m.includes('contraseña')) return 'passwordNueva'
  if (m.includes('email')) return 'email'
  if (m.includes('nombre')) return 'nombre'
  return null
}

/** Mapea errores de FluentValidation (`errors`) y mensajes de AppException a campos del perfil. */
export function mapPerfilFieldErrors(e: unknown): Partial<Record<PerfilCampo, string>> {
  const data = (e as { response?: { data?: { errors?: ApiErrorItem[]; message?: string } } })?.response
    ?.data
  const result: Partial<Record<PerfilCampo, string>> = {}

  for (const item of data?.errors ?? []) {
    const prop = (item.propertyName ?? item.PropertyName ?? '').toLowerCase()
    const msg = item.errorMessage ?? item.ErrorMessage
    if (!msg) continue
    const campo = PROPERTY_MAP[prop]
    if (campo) result[campo] = msg
  }

  const msg = data?.message?.trim()
  if (msg && msg !== 'Validación fallida.') {
    const campo = inferCampoFromMessage(msg)
    if (campo && !result[campo]) result[campo] = msg
  }

  return result
}

export function soloDigitosTelefono(valor: string, max = 10): string {
  return valor.replace(/\D/g, '').slice(0, max)
}