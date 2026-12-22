import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter } from 'react-router'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import App from '../../App'
import { resetCsrfToken } from '../../services/api'
import type { CurrentUser } from '../../types/auth'

function jsonResponse(body: unknown, status = 200): Response {
  return new Response(JSON.stringify(body), {
    status,
    headers: { 'Content-Type': 'application/json' },
  })
}

function renderAt(initialPath: string) {
  return render(
    <MemoryRouter initialEntries={[initialPath]}>
      <App />
    </MemoryRouter>,
  )
}

describe('Authentication and role-based routing', () => {
  beforeEach(() => {
    resetCsrfToken()
    vi.restoreAllMocks()
  })

  it('validates login fields on submit without calling login API', async () => {
    const fetchMock = vi.spyOn(globalThis, 'fetch').mockImplementation(async (input) => {
      if (String(input) === '/api/auth/me') {
        return jsonResponse({ error: 'Unauthorized' }, 401)
      }
      throw new Error(`Unexpected fetch: ${String(input)}`)
    })

    const user = userEvent.setup()
    renderAt('/login')

    await screen.findByRole('heading', { name: 'Iniciar sesión' })
    await user.click(screen.getByRole('button', { name: 'Ingresar' }))

    expect(screen.getByText('Ingresa un correo electrónico válido.')).toBeInTheDocument()
    expect(screen.getByText('Ingresa tu contraseña.')).toBeInTheDocument()
    expect(fetchMock).toHaveBeenCalledTimes(1)
  })

  it('shows server error message on 401 and 429 login responses', async () => {
    let loginAttempt = 0
    vi.spyOn(globalThis, 'fetch').mockImplementation(async (input) => {
      const url = String(input)
      if (url === '/api/auth/me') {
        return jsonResponse({}, 401)
      }
      if (url === '/api/auth/csrf') {
        return jsonResponse({ token: 'csrf-tok' }, 200)
      }
      if (url === '/api/auth/login') {
        loginAttempt += 1
        return loginAttempt === 1
          ? jsonResponse({ error: 'Invalid email or password.' }, 401)
          : jsonResponse({ error: 'Too many login attempts.' }, 429)
      }
      throw new Error(`Unexpected fetch: ${url}`)
    })

    const user = userEvent.setup()
    renderAt('/login')

    await screen.findByRole('heading', { name: 'Iniciar sesión' })
    await user.type(screen.getByLabelText('Correo institucional'), 'staff@northbridge.edu')
    await user.type(screen.getByLabelText('Contraseña'), 'WrongPass#1')
    await user.click(screen.getByRole('button', { name: 'Ingresar' }))

    expect(await screen.findByRole('alert')).toHaveTextContent('Correo o contraseña incorrectos.')

    await user.click(screen.getByRole('button', { name: 'Ingresar' }))
    expect(await screen.findByRole('alert')).toHaveTextContent(
      'Demasiados intentos de inicio de sesión.',
    )
  })

  it('redirects unauthenticated visitor from /verify/:token to /login and returns after sign-in (D-001)', async () => {
    const verifierUser: CurrentUser = {
      id: 'u-verifier',
      email: 'verifier@northbridge.edu',
      fullName: 'Valeria Verifier',
      role: 'Verifier',
    }

    vi.spyOn(globalThis, 'fetch').mockImplementation(async (input, init) => {
      const url = String(input)
      if (url === '/api/auth/me') {
        return jsonResponse({}, 401)
      }
      if (url === '/api/auth/csrf') {
        return jsonResponse({ token: 'csrf-token-1' }, 200)
      }
      if (url === '/api/auth/login') {
        const headers = init?.headers as Record<string, string>
        expect(headers['X-CSRF-TOKEN']).toBe('csrf-token-1')
        return jsonResponse(verifierUser, 200)
      }
      if (url === '/api/verify/opaque-token-xyz') {
        return jsonResponse({
          outcome: 'valid',
          isValid: true,
          checkedAt: '2026-12-19T22:00:00Z',
          credential: {
            firstName: 'Ada',
            lastName: 'Lovelace',
            studentCode: 'STU-2026-0001',
            institutionName: 'Northbridge Institute',
            programName: 'Computer Science',
            credentialNumber: 'CRD-2026-0001',
            status: 'Active',
            expiresAt: '2027-01-01T00:00:00Z',
            hasPhoto: false,
            photoUrl: null,
          },
        })
      }
      throw new Error(`Unexpected fetch: ${url}`)
    })

    const user = userEvent.setup()
    renderAt('/verify/opaque-token-xyz')

    // Unauthenticated visitor sees only sign-in screen, never verification UI
    expect(await screen.findByRole('heading', { name: 'Iniciar sesión' })).toBeInTheDocument()
    expect(screen.queryByText(/Credencial válida/i)).not.toBeInTheDocument()

    await user.type(screen.getByLabelText('Correo institucional'), 'verifier@northbridge.edu')
    await user.type(screen.getByLabelText('Contraseña'), 'ValidPass#2026')
    await user.click(screen.getByRole('button', { name: 'Ingresar' }))

    // Returned to /verify/opaque-token-xyz after login and shows verification result
    expect(await screen.findByText('Credencial válida')).toBeInTheDocument()
    expect(screen.getByText('Ada Lovelace')).toBeInTheDocument()
  })

  it('restricts navigation and direct URL access by role for Registrar', async () => {
    const registrarUser: CurrentUser = {
      id: 'u-registrar',
      email: 'registrar@northbridge.edu',
      fullName: 'Rosa Registrar',
      role: 'Registrar',
    }

    vi.spyOn(globalThis, 'fetch').mockImplementation(async (input) => {
      if (String(input) === '/api/auth/me') {
        return jsonResponse(registrarUser, 200)
      }
      throw new Error(`Unexpected fetch: ${String(input)}`)
    })

    renderAt('/verify/some-token')

    // Direct URL navigation to /verify/:token is blocked for Registrar
    expect(await screen.findByRole('heading', { name: 'Acceso denegado' })).toBeInTheDocument()
    expect(screen.getByText(/HTTP 403/i)).toBeInTheDocument()

    // Sidebar only shows Registrar links
    const nav = screen.getByRole('navigation')
    expect(nav).toHaveTextContent('Estudiantes')
    expect(nav).toHaveTextContent('Credenciales')
    expect(nav).toHaveTextContent('Auditoría')
    expect(nav).not.toHaveTextContent('Verificación')
    expect(nav).not.toHaveTextContent('Usuarios')
    expect(nav).not.toHaveTextContent('Institución')
  })

  it('sends CSRF token on logout and returns user to /login', async () => {
    const adminUser: CurrentUser = {
      id: 'u-admin',
      email: 'admin@northbridge.edu',
      fullName: 'Ada Admin',
      role: 'Admin',
    }

    let logoutCsrfHeader: string | undefined
    vi.spyOn(globalThis, 'fetch').mockImplementation(async (input, init) => {
      const url = String(input)
      if (url === '/api/auth/me') {
        return jsonResponse(adminUser, 200)
      }
      if (url === '/api/dashboard') {
        return jsonResponse({
          totalStudents: 0,
          activeStudents: 0,
          activeCredentials: 0,
          expiredCredentials: 0,
          suspendedCredentials: 0,
          recentStudents: [],
          recentCredentialActivity: [],
          programDistribution: [],
        })
      }
      if (url === '/api/auth/csrf') {
        return jsonResponse({ token: 'csrf-logout-token' }, 200)
      }
      if (url === '/api/auth/logout') {
        const headers = init?.headers as Record<string, string>
        logoutCsrfHeader = headers['X-CSRF-TOKEN']
        return new Response(null, { status: 204 })
      }
      throw new Error(`Unexpected fetch: ${url}`)
    })

    const user = userEvent.setup()
    renderAt('/')

    expect(await screen.findByRole('heading', { name: 'Panel institucional' })).toBeInTheDocument()
    await user.click(screen.getByRole('button', { name: 'Cerrar sesión' }))

    await waitFor(() => {
      expect(screen.getByRole('heading', { name: 'Iniciar sesión' })).toBeInTheDocument()
    })
    expect(logoutCsrfHeader).toBe('csrf-logout-token')
  })

  it('clears previous route on explicit logout so next user lands on their own default route', async () => {
    const adminUser: CurrentUser = {
      id: 'u-admin',
      email: 'admin@northbridge.edu',
      fullName: 'Ada Admin',
      role: 'Admin',
    }
    const verifierUser: CurrentUser = {
      id: 'u-verifier',
      email: 'verifier@northbridge.edu',
      fullName: 'Valeria Verifier',
      role: 'Verifier',
    }

    vi.spyOn(globalThis, 'fetch').mockImplementation(async (input) => {
      const url = String(input)
      if (url === '/api/auth/me') return jsonResponse(adminUser, 200)
      if (url === '/api/institution-settings/branding') {
        return jsonResponse({
          institutionName: 'Northbridge Institute',
          hasLogo: false,
          logoUrl: null,
          updatedAt: '2026-12-20T00:00:00Z',
        })
      }
      if (url === '/api/users') return jsonResponse([], 200)
      if (url === '/api/auth/csrf') return jsonResponse({ token: 'csrf-switch' }, 200)
      if (url === '/api/auth/logout') return new Response(null, { status: 204 })
      if (url === '/api/auth/login') return jsonResponse(verifierUser, 200)
      throw new Error(`Unexpected fetch: ${url}`)
    })

    const user = userEvent.setup()
    renderAt('/users')

    expect(await screen.findByRole('heading', { name: 'Gestión de usuarios' })).toBeInTheDocument()
    await user.click(screen.getByRole('button', { name: 'Cerrar sesión' }))
    expect(await screen.findByRole('heading', { name: 'Iniciar sesión' })).toBeInTheDocument()

    await user.type(screen.getByLabelText('Correo institucional'), 'verifier@northbridge.edu')
    await user.type(screen.getByLabelText('Contraseña'), 'VerifyPass#2026')
    await user.click(screen.getByRole('button', { name: 'Ingresar' }))

    // Verifier must land on /verify, NOT /users (HTTP 403)
    expect(await screen.findByRole('heading', { name: 'Verificación de credenciales' })).toBeInTheDocument()
  })
})
