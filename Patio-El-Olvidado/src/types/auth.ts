export interface UsuarioAuth {
  id: number
  nombre: string
  email: string
  rol: string
}

export interface AuthResponse {
  accessToken: string
  refreshToken: string
  accessTokenExpiresAt: string
  usuario: UsuarioAuth
}

export interface MessageResponse {
  message: string
}

export interface LoginPayload {
  email: string
  password: string
}

export interface GoogleLoginPayload {
  idToken: string
}

export interface RefreshPayload {
  refreshToken: string
}

export interface LogoutPayload {
  refreshToken: string
}

export interface ForgotPasswordPayload {
  email: string
}

export interface ResetPasswordPayload {
  token: string
  newPassword: string
}

export interface PerfilCliente {
  id: number
  nombre: string
  email: string
  rol: string
  authProvider: string
  puedeCambiarPassword: boolean
  puedeCambiarEmail: boolean
  tieneFicha: boolean
  telefono: string | null
  visitas: number | null
}

export interface UpdatePerfilClientePayload {
  nombre: string
  email: string
  telefono?: string | null
  passwordActual?: string | null
  passwordNueva?: string | null
}
