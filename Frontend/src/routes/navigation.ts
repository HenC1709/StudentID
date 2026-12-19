import type { UserRole } from '../types/auth'

export interface NavItem {
  to: string
  label: string
  roles: readonly UserRole[]
}

export const NAV_ITEMS: readonly NavItem[] = [
  { to: '/', label: 'Inicio', roles: ['Admin', 'Registrar'] },
  { to: '/students', label: 'Estudiantes', roles: ['Admin', 'Registrar'] },
  { to: '/credentials', label: 'Credenciales', roles: ['Admin', 'Registrar'] },
  { to: '/verify', label: 'Verificación', roles: ['Admin', 'Verifier'] },
  { to: '/audit', label: 'Auditoría', roles: ['Admin', 'Registrar'] },
  { to: '/users', label: 'Usuarios', roles: ['Admin'] },
  { to: '/settings', label: 'Institución', roles: ['Admin'] },
]

export function getNavItemsForRole(role: UserRole): NavItem[] {
  return NAV_ITEMS.filter((item) => item.roles.includes(role))
}

export function getDefaultRouteForRole(role: UserRole): string {
  return role === 'Verifier' ? '/verify' : '/'
}

export function getSafeReturnPath(candidate: unknown, fallback: string): string {
  if (typeof candidate !== 'string') {
    return fallback
  }
  if (!candidate.startsWith('/') || candidate.startsWith('//') || candidate.startsWith('/login')) {
    return fallback
  }
  return candidate
}
