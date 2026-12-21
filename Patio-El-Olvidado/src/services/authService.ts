import api from './api'
import type {
  AuthResponse,
  ForgotPasswordPayload,
  GoogleLoginPayload,
  LoginPayload,
  LogoutPayload,
  MessageResponse,
  RefreshPayload,
  ResetPasswordPayload,
  PerfilCliente,
  UpdatePerfilClientePayload,
} from '../types/auth'

export const authService = {
  login(payload: LoginPayload) {
    return api.post<AuthResponse>('/api/auth/login', payload)
  },
  loginWithGoogle(payload: GoogleLoginPayload) {
    return api.post<AuthResponse>('/api/auth/google', payload)
  },
  refresh(payload: RefreshPayload) {
    return api.post<AuthResponse>('/api/auth/refresh', payload)
  },
  logout(payload: LogoutPayload) {
    return api.post<MessageResponse>('/api/auth/logout', payload)
  },
  forgotPassword(payload: ForgotPasswordPayload) {
    return api.post<MessageResponse>('/api/auth/forgot-password', payload)
  },
  resetPassword(payload: ResetPasswordPayload) {
    return api.post<MessageResponse>('/api/auth/reset-password', payload)
  },
  getMe() {
    return api.get<PerfilCliente>('/api/auth/me')
  },
  updateMe(payload: UpdatePerfilClientePayload) {
    return api.put<PerfilCliente>('/api/auth/me', payload)
  },
}
