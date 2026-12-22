import { Link, Navigate, Outlet, useLocation } from 'react-router'
import { useAuth } from '../context/authContext'
import type { UserRole } from '../types/auth'
import { getDefaultRouteForRole } from './navigation'

interface ProtectedRouteProps {
  allowedRoles?: readonly UserRole[]
}

export function ProtectedRoute({ allowedRoles }: ProtectedRouteProps) {
  const { status, user, suppressReturnPath } = useAuth()
  const location = useLocation()

  if (status === 'loading') {
    return (
      <div
        role="status"
        className="flex min-h-screen items-center justify-center bg-background px-4 text-sm text-muted"
      >
        Verificando sesión…
      </div>
    )
  }

  if (status === 'unauthenticated' || !user) {
    const returnTo = `${location.pathname}${location.search}`
    return <Navigate to="/login" replace state={suppressReturnPath ? null : { from: returnTo }} />
  }

  if (allowedRoles && !allowedRoles.includes(user.role)) {
    return (
      <section aria-labelledby="forbidden-heading" className="max-w-lg py-6">
        <p className="text-xs font-semibold tracking-wider text-danger uppercase">HTTP 403</p>
        <h1 id="forbidden-heading" className="mt-2 text-2xl font-semibold text-primary">
          Acceso denegado
        </h1>
        <p className="mt-2 text-sm text-muted">
          Tu rol actual ({user.role}) no tiene autorización para acceder a esta sección.
        </p>
        <div className="mt-6">
          <Link
            to={getDefaultRouteForRole(user.role)}
            className="inline-flex items-center rounded-md bg-primary px-4 py-2 text-sm font-medium text-surface hover:opacity-90"
          >
            Volver a mi panel
          </Link>
        </div>
      </section>
    )
  }

  return <Outlet />
}
