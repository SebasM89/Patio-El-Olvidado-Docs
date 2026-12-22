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

function readApiErrorItems(e: unknown): ApiErrorItem[] {
  return (
    (e as { response?: { data?: { errors?: ApiErrorItem[] } } })?.response?.data?.errors ?? []
  )
}

/** Mensajes concretos de FluentValidation (`errors[]`) o `message` si no es el banner genérico. */
export function listApiValidationMessages(e: unknown, fallback = ''): string[] {
  const data = (e as { response?: { data?: { errors?: ApiErrorItem[]; message?: string } } })
    ?.response?.data
  const mensajes = readApiErrorItems(e)
    .map((item) => item.errorMessage ?? item.ErrorMessage)
    .filter((item): item is string => Boolean(item?.trim()))
  const unicos = [...new Set(mensajes.map((m) => m.trim()))]
  if (unicos.length) return unicos

  const msg = data?.message?.trim()
  if (msg && msg !== 'Validación fallida.') return [msg]
  return fallback ? [fallback] : []
}

export function apiMessage(e: unknown, fallback: string): string {
  return listApiValidationMessages(e, fallback)[0] ?? fallback
}

export function firstApiErrorMessage(e: unknown, fallback: string): string {
  const list = listApiValidationMessages(e, fallback)
  const especifico = list.find((m) => m !== 'Validación fallida.')
  return especifico ?? fallback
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