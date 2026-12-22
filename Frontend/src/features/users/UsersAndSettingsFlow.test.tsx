import { render, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter } from 'react-router'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import App from '../../App'
import { resetCsrfToken } from '../../services/api'
import type { CurrentUser, InstitutionSettings } from '../../types/auth'
import type { UserListItem } from '../../types/users'

const ADMIN_USER: CurrentUser = {
  id: 'u-admin',
  email: 'admin@northbridge.edu',
  fullName: 'Ada Admin',
  role: 'Admin',
}

const REGISTRAR_USER: CurrentUser = {
  id: 'u-reg',
  email: 'registrar@northbridge.edu',
  fullName: 'Rosa Registrar',
  role: 'Registrar',
}

function jsonResponse(body: unknown, status = 200): Response {
  return new Response(JSON.stringify(body), {
    status,
    headers: { 'Content-Type': 'application/json' },
  })
}

function renderAt(path: string) {
  return render(
    <MemoryRouter initialEntries={[path]}>
      <App />
    </MemoryRouter>,
  )
}

describe('User management and Institution settings flows (Sprint 7B)', () => {
  beforeEach(() => {
    resetCsrfToken()
    vi.restoreAllMocks()
  })

  it('lists users, protects self account, creates a user, updates role, and confirms deactivation', async () => {
    const users: UserListItem[] = [
      {
        id: 'u-admin',
        email: 'admin@northbridge.edu',
        fullName: 'Ada Admin',
        role: 'Admin',
        isActive: true,
        createdAt: '2026-12-01T00:00:00Z',
      },
      {
        id: 'u-reg',
        email: 'registrar@northbridge.edu',
        fullName: 'Rosa Registrar',
        role: 'Registrar',
        isActive: true,
        createdAt: '2026-12-02T00:00:00Z',
      },
    ]

    let createdPayload: Record<string, unknown> | null = null
    let roleChangedTo: string | null = null
    let statusChangedTo: boolean | null = null

    vi.spyOn(globalThis, 'fetch').mockImplementation(async (input, init) => {
      const url = String(input)
      const method = init?.method ?? 'GET'

      if (url === '/api/auth/me') return jsonResponse(ADMIN_USER)
      if (url === '/api/auth/csrf') return jsonResponse({ token: 'csrf-7b' })
      if (url === '/api/users' && method === 'GET') return jsonResponse(users)

      if (url === '/api/users' && method === 'POST') {
        const headers = init?.headers as Record<string, string>
        expect(headers['X-CSRF-TOKEN']).toBe('csrf-7b')
        createdPayload = JSON.parse(String(init?.body)) as Record<string, unknown>
        return jsonResponse(
          {
            id: 'u-ver',
            email: createdPayload.email,
            fullName: createdPayload.fullName,
            role: createdPayload.role,
            isActive: true,
            createdAt: '2026-12-20T12:00:00Z',
          },
          201,
        )
      }

      if (url === '/api/users/u-reg/role' && method === 'PUT') {
        const body = JSON.parse(String(init?.body)) as { role: UserListItem['role'] }
        roleChangedTo = body.role
        return jsonResponse({ ...users[1], role: body.role })
      }

      if (url === '/api/users/u-reg/status' && method === 'PUT') {
        const body = JSON.parse(String(init?.body)) as { isActive: boolean }
        statusChangedTo = body.isActive
        return jsonResponse({ ...users[1], isActive: body.isActive })
      }

      throw new Error(`Unexpected fetch: ${method} ${url}`)
    })

    const user = userEvent.setup()
    renderAt('/users')

    expect(await screen.findByText('Tu cuenta')).toBeInTheDocument()
    expect(screen.getByText('Rosa Registrar')).toBeInTheDocument()

    // Self role select must be disabled
    expect(screen.getByLabelText('Rol de Ada Admin')).toBeDisabled()

    // Create new Verifier user
    await user.click(screen.getByRole('button', { name: 'Nuevo usuario' }))
    await user.type(screen.getByLabelText('Nombre completo'), 'Valeria Verifier')
    await user.type(screen.getByLabelText('Correo institucional'), 'verifier@northbridge.edu')
    await user.type(screen.getByLabelText('Contraseña inicial'), 'VerifyPass#2026')
    await user.selectOptions(screen.getByLabelText('Rol asignado'), 'Verifier')
    await user.click(screen.getByRole('button', { name: 'Crear usuario' }))

    expect(await screen.findByText('Valeria Verifier')).toBeInTheDocument()
    expect(createdPayload).toMatchObject({
      fullName: 'Valeria Verifier',
      email: 'verifier@northbridge.edu',
      role: 'Verifier',
    })

    // Update Rosa Registrar's role to Verifier
    await user.selectOptions(screen.getByLabelText('Rol de Rosa Registrar'), 'Verifier')
    expect(await screen.findByText(/Rol de Rosa Registrar actualizado a Verifier/i)).toBeInTheDocument()
    expect(roleChangedTo).toBe('Verifier')

    // Deactivate requires explicit confirmation
    const rosaRow = screen.getByText('Rosa Registrar').closest('li') as HTMLElement
    await user.click(within(rosaRow).getByRole('button', { name: 'Desactivar' }))
    expect(statusChangedTo).toBeNull()

    const dialog = screen.getByRole('alertdialog')
    await user.click(within(dialog).getByRole('button', { name: 'Confirmar desactivación' }))
    expect(await screen.findByText(/Cuenta de Rosa Registrar desactivada/i)).toBeInTheDocument()
    expect(statusChangedTo).toBe(false)
  })

  it('blocks Registrar from accessing /users with HTTP 403', async () => {
    vi.spyOn(globalThis, 'fetch').mockImplementation(async (input) => {
      if (String(input) === '/api/auth/me') return jsonResponse(REGISTRAR_USER)
      throw new Error(`Unexpected fetch: ${String(input)}`)
    })

    renderAt('/users')
    expect(await screen.findByRole('heading', { name: 'Acceso denegado' })).toBeInTheDocument()
  })

  it('loads and updates InstitutionSettings and validates/uploads the institutional logo', async () => {
    const initialSettings: InstitutionSettings = {
      institutionName: 'Northbridge Institute',
      hasLogo: false,
      logoUrl: null,
      verificationInstructions: 'Initial verification instructions.',
      defaultCredentialValidityMonths: 12,
      updatedAt: '2026-12-19T00:00:00Z',
    }

    let putPayload: Record<string, unknown> | null = null
    let logoUploaded = false

    vi.spyOn(globalThis, 'fetch').mockImplementation(async (input, init) => {
      const url = String(input)
      const method = init?.method ?? 'GET'

      if (url === '/api/auth/me') return jsonResponse(ADMIN_USER)
      if (url === '/api/auth/csrf') return jsonResponse({ token: 'csrf-settings' })
      if (url === '/api/institution-settings/branding' && method === 'GET') {
        return jsonResponse({
          institutionName: initialSettings.institutionName,
          hasLogo: initialSettings.hasLogo,
          logoUrl: initialSettings.logoUrl,
          updatedAt: initialSettings.updatedAt,
        })
      }
      if (url === '/api/institution-settings' && method === 'GET') {
        return jsonResponse(initialSettings)
      }
      if (url === '/api/institution-settings' && method === 'PUT') {
        putPayload = JSON.parse(String(init?.body)) as Record<string, unknown>
        return jsonResponse({
          institutionName: putPayload.institutionName,
          hasLogo: false,
          logoUrl: null,
          verificationInstructions: putPayload.verificationInstructions,
          defaultCredentialValidityMonths: putPayload.defaultCredentialValidityMonths,
          updatedAt: '2026-12-20T18:00:00Z',
        })
      }
      if (url === '/api/institution-settings/logo' && method === 'POST') {
        logoUploaded = true
        return jsonResponse({
          institutionName: 'Northbridge College',
          hasLogo: true,
          logoUrl: '/api/institution-settings/logo',
          verificationInstructions: 'Present card at campus gate.',
          defaultCredentialValidityMonths: 18,
          updatedAt: '2026-12-20T18:05:00Z',
        })
      }

      throw new Error(`Unexpected fetch: ${method} ${url}`)
    })

    const user = userEvent.setup({ applyAccept: false })
    renderAt('/settings')

    const nameInput = await screen.findByLabelText('Nombre de la institución')
    expect(nameInput).toHaveValue('Northbridge Institute')

    await user.clear(nameInput)
    await user.type(nameInput, 'Northbridge College')

    const monthsInput = screen.getByLabelText('Vigencia predeterminada (meses)')
    await user.clear(monthsInput)
    await user.type(monthsInput, '18')

    const instructionsInput = screen.getByLabelText('Instrucciones de verificación')
    await user.clear(instructionsInput)
    await user.type(instructionsInput, 'Present card at campus gate.')

    await user.click(screen.getByRole('button', { name: 'Guardar cambios' }))

    expect(
      await screen.findByText('Configuración institucional guardada correctamente.'),
    ).toBeInTheDocument()
    expect(putPayload).toEqual({
      institutionName: 'Northbridge College',
      defaultCredentialValidityMonths: 18,
      verificationInstructions: 'Present card at campus gate.',
    })

    // Reject unsupported file type client-side without calling backend
    const fileInput = screen.getByLabelText('Subir logotipo') as HTMLInputElement
    const invalidFile = new File(['not-an-image'], 'logo.txt', { type: 'text/plain' })
    await user.upload(fileInput, invalidFile)
    expect(screen.getByRole('alert')).toHaveTextContent(/Formato no permitido/i)
    expect(logoUploaded).toBe(false)

    // Upload valid PNG logo
    const validPng = new File([new Uint8Array([0x89, 0x50, 0x4e, 0x47])], 'crest.png', {
      type: 'image/png',
    })
    await user.upload(fileInput, validPng)
    expect(await screen.findByText(/Logotipo actualizado/i)).toBeInTheDocument()
    expect(logoUploaded).toBe(true)

    // Both settings preview and sidebar/mobile branding immediately reflect updated name & logo (without "StudentID")
    const nav = screen.getByLabelText('Navegación principal')
    expect(within(nav).getByText('Northbridge College')).toBeInTheDocument()
    expect(within(nav).queryByText('StudentID')).not.toBeInTheDocument()
    expect(within(nav).getByAltText('Logotipo de Northbridge College')).toBeInTheDocument()
  })
})
