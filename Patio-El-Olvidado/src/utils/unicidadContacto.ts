export function emailNormalizado(email: string | null | undefined): string {
  return (email ?? '').trim().toLowerCase()
}

export function emailOcupado(
  email: string,
  ocupados: Array<string | null | undefined>,
): boolean {
  const clave = emailNormalizado(email)
  if (!clave) return false
  return ocupados.some((item) => emailNormalizado(item) === clave)
}

export function telefonoClave(telefono: string | null | undefined): string {
  const trimmed = (telefono ?? '').trim()
  if (!trimmed || trimmed.toUpperCase() === 'N/A') return ''
  const digits = trimmed.replace(/\D/g, '')
  if (digits.startsWith('549') && digits.length >= 12) return digits.slice(3)
  if (digits.startsWith('54') && digits.length >= 11) return digits.slice(2)
  return digits
}

export function telefonoOcupado(
  telefono: string,
  ocupados: Array<string | null | undefined>,
): boolean {
  const clave = telefonoClave(telefono)
  if (!clave) return false
  return ocupados.some((item) => telefonoClave(item) === clave)
}
