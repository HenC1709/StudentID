import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter } from 'react-router'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import App from '../../App'
import { resetCsrfToken } from '../../services/api'
import type { CurrentUser } from '../../types/auth'
import type { CredentialRecord } from '../../types/credentials'
import type { PagedResponse, StudentDetail, StudentListItem } from '../../types/students'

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

const ACTIVE_CREDENTIAL: CredentialRecord = {
  id: 'cred-1',
  studentId: 'stu-1',
  studentCode: 'STU-2026-0001',
  studentFullName: 'Ada Lovelace',
  studentIsActive: true,
  programCode: 'CS-101',
  programName: 'Computer Science',
  credentialNumber: 'CRD-2026-0001',
  issuedAt: '2026-01-01T00:00:00Z',
  expiresAt: '2027-01-01T00:00:00Z',
  status: 'Active',
  effectiveStatus: 'Active',
  replacedByCredentialId: null,
  replacedByCredentialNumber: null,
  createdAt: '2026-01-01T00:00:00Z',
}

const SUSPENDED_CREDENTIAL: CredentialRecord = {
  ...ACTIVE_CREDENTIAL,
  id: 'cred-2',
  credentialNumber: 'CRD-2026-0002',
  status: 'Suspended',
  effectiveStatus: 'Suspended',
}

const ELIGIBLE_STUDENT: StudentListItem = {
  id: 'stu-2',
  studentCode: 'STU-2026-0002',
  firstName: 'Grace',
  lastName: 'Hopper',
  documentNumber: 'DOC-2002',
  email: 'grace@northbridge.edu',
  phone: null,
  hasPhoto: false,
  photoUrl: null,
  programId: 'prog-cs',
  programCode: 'CS-101',
  programName: 'Computer Science',
  enrollmentDate: '2026-02-01T00:00:00Z',
  isActive: true,
  deactivatedAt: null,
  currentCredentialStatus: 'None',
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

describe('Credential Management flows (Sprint 4)', () => {
  beforeEach(() => {
    resetCsrfToken()
    vi.restoreAllMocks()
  })

  it('shows Registrar only Renew/Suspend actions and hides Admin-only Reactivate/Revoke (D-009)', async () => {
    vi.spyOn(globalThis, 'fetch').mockImplementation(async (input) => {
      const url = String(input)
      if (url === '/api/auth/me') return jsonResponse(REGISTRAR_USER)
      if (url.startsWith('/api/credentials')) {
        const paged: PagedResponse<CredentialRecord> = {
          items: [ACTIVE_CREDENTIAL, SUSPENDED_CREDENTIAL],
          page: 1,
          pageSize: 10,
          totalCount: 2,
          totalPages: 1,
        }
        return jsonResponse(paged)
      }
      throw new Error(`Unexpected fetch: ${url}`)
    })

    renderAt('/credentials')

    expect(await screen.findAllByText('CRD-2026-0001')).toHaveLength(2)
    expect(screen.getAllByRole('button', { name: 'Renovar' }).length).toBeGreaterThan(0)
    expect(screen.getAllByRole('button', { name: 'Suspender' }).length).toBeGreaterThan(0)
    expect(screen.queryByRole('button', { name: 'Reactivar' })).not.toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Revocar' })).not.toBeInTheDocument()
  })

  it('allows Admin to issue a credential and requires confirmation before revoking', async () => {
    let revokeCalls = 0
    let issuedOnce = false
    const issuedRecord: CredentialRecord = {
      ...ACTIVE_CREDENTIAL,
      id: 'cred-new',
      studentId: ELIGIBLE_STUDENT.id,
      studentCode: ELIGIBLE_STUDENT.studentCode,
      studentFullName: 'Grace Hopper',
      credentialNumber: 'CRD-2026-0099',
    }

    vi.spyOn(globalThis, 'fetch').mockImplementation(async (input, init) => {
      const url = String(input)
      if (url === '/api/auth/me') return jsonResponse(ADMIN_USER)
      if (url === '/api/auth/csrf') return jsonResponse({ token: 'csrf-cred' })
      if (url.startsWith('/api/students')) {
        const paged: PagedResponse<StudentListItem> = {
          items: [ELIGIBLE_STUDENT],
          page: 1,
          pageSize: 100,
          totalCount: 1,
          totalPages: 1,
        }
        return jsonResponse(paged)
      }
      if (url === '/api/credentials' && init?.method === 'POST') {
        issuedOnce = true
        return jsonResponse(issuedRecord, 201)
      }
      if (url === `/api/credentials/${ACTIVE_CREDENTIAL.id}/revoke` && init?.method === 'POST') {
        revokeCalls += 1
        return jsonResponse({ ...ACTIVE_CREDENTIAL, status: 'Revoked', effectiveStatus: 'Revoked' })
      }
      if (url.startsWith('/api/credentials')) {
        const items = issuedOnce ? [issuedRecord, ACTIVE_CREDENTIAL] : [ACTIVE_CREDENTIAL]
        const paged: PagedResponse<CredentialRecord> = {
          items,
          page: 1,
          pageSize: 10,
          totalCount: items.length,
          totalPages: 1,
        }
        return jsonResponse(paged)
      }
      throw new Error(`Unexpected fetch: ${url}`)
    })

    const user = userEvent.setup()
    renderAt('/credentials')

    await screen.findAllByText('CRD-2026-0001')

    // Issue new credential
    await user.click(screen.getByRole('button', { name: 'Emitir credencial' }))
    await screen.findByLabelText('Estudiante')
    await user.click(screen.getByRole('button', { name: 'Confirmar emisión' }))

    expect(await screen.findByText(/Credencial CRD-2026-0099 emitida correctamente/i)).toBeInTheDocument()

    // Revoke requires explicit confirmation before firing POST
    const revokeButtons = screen.getAllByRole('button', { name: 'Revocar' })
    await user.click(revokeButtons[revokeButtons.length - 1])
    expect(revokeCalls).toBe(0)
    expect(screen.getByText('¿Revocar permanentemente?')).toBeInTheDocument()

    await user.click(screen.getByRole('button', { name: 'Confirmar' }))
    await waitFor(() => {
      expect(revokeCalls).toBe(1)
    })
  })

  it('displays credential history on StudentDetailPage and blocks issuing for inactive student', async () => {
    const inactiveStudent: StudentDetail = {
      ...ELIGIBLE_STUDENT,
      id: 'stu-inactive',
      isActive: false,
      deactivatedAt: '2026-05-01T00:00:00Z',
      createdAt: '2026-02-01T00:00:00Z',
      updatedAt: '2026-05-01T00:00:00Z',
    }
    const supersededCred: CredentialRecord = {
      ...ACTIVE_CREDENTIAL,
      id: 'cred-old',
      studentId: inactiveStudent.id,
      studentIsActive: false,
      status: 'Superseded',
      effectiveStatus: 'Superseded',
      replacedByCredentialId: 'cred-new',
      replacedByCredentialNumber: 'CRD-2026-0005',
    }

    vi.spyOn(globalThis, 'fetch').mockImplementation(async (input) => {
      const url = String(input)
      if (url === '/api/auth/me') return jsonResponse(ADMIN_USER)
      if (url === `/api/students/${inactiveStudent.id}`) return jsonResponse(inactiveStudent)
      if (url === `/api/students/${inactiveStudent.id}/credentials`) return jsonResponse([supersededCred])
      throw new Error(`Unexpected fetch: ${url}`)
    })

    renderAt(`/students/${inactiveStudent.id}`)

    expect(await screen.findByText('Credenciales e historial')).toBeInTheDocument()
    expect(screen.getByText(/Reemplazada por CRD-2026-0005/i)).toBeInTheDocument()
    expect(screen.getByText(/Este estudiante está inactivo/i)).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Emitir credencial' })).not.toBeInTheDocument()
  })
})
