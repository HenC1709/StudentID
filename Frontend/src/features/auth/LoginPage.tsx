import { useState, type FormEvent } from 'react'
import { Navigate, useLocation, useNavigate } from 'react-router'
import { useAuth } from '../../context/authContext'
import { getDefaultRouteForRole, getSafeReturnPath } from '../../routes/navigation'
import { ApiError } from '../../services/api'

interface LoginLocationState {
  from?: string
}

export function LoginPage() {
  const { status, user, login } = useAuth()
  const location = useLocation()
  const navigate = useNavigate()

  const [email, setEmail] = useState('')
  const [password, setPassword] = useState('')
  const [emailError, setEmailError] = useState<string | null>(null)
  const [passwordError, setPasswordError] = useState<string | null>(null)
  const [submitError, setSubmitError] = useState<string | null>(null)
  const [submitting, setSubmitting] = useState(false)

  const state = location.state as LoginLocationState | null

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

  if (status === 'authenticated' && user) {
    const target = getSafeReturnPath(state?.from, getDefaultRouteForRole(user.role))
    return <Navigate to={target} replace />
  }

  async function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()

    const trimmedEmail = email.trim()
    let valid = true

    if (!trimmedEmail || !/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(trimmedEmail)) {
      setEmailError('Ingresa un correo electrónico válido.')
      valid = false
    } else {
      setEmailError(null)
    }

    if (!password) {
      setPasswordError('Ingresa tu contraseña.')
      valid = false
    } else {
      setPasswordError(null)
    }

    if (!valid) {
      return
    }

    setSubmitError(null)
    setSubmitting(true)

    try {
      const signedInUser = await login(trimmedEmail, password)
      const target = getSafeReturnPath(state?.from, getDefaultRouteForRole(signedInUser.role))
      navigate(target, { replace: true })
    } catch (error) {
      if (error instanceof ApiError) {
        if (error.status === 401) {
          setSubmitError('Correo o contraseña incorrectos.')
        } else if (error.status === 429) {
          setSubmitError('Demasiados intentos de inicio de sesión. Espera un minuto e inténtalo de nuevo.')
        } else {
          setSubmitError(error.message)
        }
      } else {
        setSubmitError('No se pudo conectar con el servidor. Inténtalo nuevamente.')
      }
    } finally {
      setSubmitting(false)
    }
  }

  return (
    <main className="flex min-h-screen items-center justify-center bg-background px-4 py-10">
      <div className="w-full max-w-sm rounded-md border border-border bg-surface p-6 sm:p-8">
        <header className="mb-6">
          <p className="text-xs font-medium tracking-wider text-accent uppercase">
            Northbridge Institute
          </p>
          <h1 className="mt-1.5 text-2xl font-semibold tracking-tight text-primary">
            Iniciar sesión
          </h1>
          <p className="mt-1 text-sm text-muted">
            Acceso exclusivo para personal institucional autorizado.
          </p>
        </header>

        {submitError && (
          <div
            role="alert"
            className="mb-4 rounded-md border border-danger/30 bg-danger/5 px-3.5 py-2.5 text-sm text-danger"
          >
            {submitError}
          </div>
        )}

        <form onSubmit={handleSubmit} noValidate className="space-y-4">
          <div>
            <label htmlFor="login-email" className="block text-sm font-medium text-primary">
              Correo institucional
            </label>
            <input
              id="login-email"
              name="email"
              type="email"
              autoComplete="email"
              value={email}
              onChange={(e) => setEmail(e.target.value)}
              disabled={submitting}
              aria-invalid={emailError ? 'true' : 'false'}
              aria-describedby={emailError ? 'login-email-error' : undefined}
              className="mt-1.5 block w-full rounded-md border border-border bg-surface px-3 py-2 text-sm text-ink focus:border-accent focus:outline-none disabled:bg-background"
            />
            {emailError && (
              <p id="login-email-error" className="mt-1 text-xs text-danger">
                {emailError}
              </p>
            )}
          </div>

          <div>
            <label htmlFor="login-password" className="block text-sm font-medium text-primary">
              Contraseña
            </label>
            <input
              id="login-password"
              name="password"
              type="password"
              autoComplete="current-password"
              value={password}
              onChange={(e) => setPassword(e.target.value)}
              disabled={submitting}
              aria-invalid={passwordError ? 'true' : 'false'}
              aria-describedby={passwordError ? 'login-password-error' : undefined}
              className="mt-1.5 block w-full rounded-md border border-border bg-surface px-3 py-2 text-sm text-ink focus:border-accent focus:outline-none disabled:bg-background"
            />
            {passwordError && (
              <p id="login-password-error" className="mt-1 text-xs text-danger">
                {passwordError}
              </p>
            )}
          </div>

          <button
            type="submit"
            disabled={submitting}
            className="w-full rounded-md bg-primary px-4 py-2.5 text-sm font-medium text-surface transition-opacity hover:opacity-90 disabled:cursor-not-allowed disabled:opacity-60"
          >
            {submitting ? 'Ingresando…' : 'Ingresar'}
          </button>
        </form>
      </div>
    </main>
  )
}
