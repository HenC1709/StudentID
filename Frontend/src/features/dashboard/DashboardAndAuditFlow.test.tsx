import { render, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter } from 'react-router'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import App from '../../App'
import { resetCsrfToken } from '../../services/api'
import type { AuditLogItem } from '../../types/audit'
import type { CurrentUser } from '../../types/auth'
import type { DashboardSummary } from '../../types/dashboard'
import type { PagedResponse } from '../../types/students'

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

const DASHBOARD_DATA: DashboardSummary = {
  totalStudents: 12,
  activeStudents: 11,
  activeCredentials: 8,
  expiredCredentials: 2,
  suspendedCredentials: 1,
  recentStudents: [
    {
      id: 'stu-1',
      studentCode: 'STU-2026-0012',
      fullName: 'Ada Lovelace',
      programCode: 'CS-101',
      programName: 'Computer Science',
      enrollmentDate: '2026-02-15T00:00:00Z',
      isActive: true,
      createdAt: '2026-02-15T12:00:00Z',
    },
  ],
  recentCredentialActivity: [
    {
      auditId: 'aud-1',
      action: 'CredentialIssued',
      credentialId: 'cred-1',
      credentialNumber: 'CRD-2026-0012',
      actorFullName: 'Rosa Registrar',
      actorEmail: 'registrar@northbridge.edu',
      timestamp: '2026-02-16T10:30:00Z',
    },
  ],
  programDistribution: [
    {
      programId: 'prog-cs',
      programCode: 'CS-101',
      programName: 'Computer Science',
      studentCount: 9,
    },
    {
      programId: 'prog-art',
      programCode: 'ART-101',
      programName: 'Fine Arts',
      studentCount: 3,
    },
  ],
}

const AUDIT_ITEMS: AuditLogItem[] = [
  {
    id: 'a-1',
    actorUserId: 'u-reg',
    actorFullName: 'Rosa Registrar',
    actorEmail: 'registrar@northbridge.edu',
    action: 'CredentialIssued',
    entityType: 'Credential',
    entityId: 'cred-1',
    timestamp: '2026-02-16T10:30:00Z',
    previousValues: null,
    newValues: '{"credentialNumber":"CRD-2026-0012"}',
  },
]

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

describe('Dashboard and Audit History flows (Sprint 7A)', () => {
  beforeEach(() => {
    resetCsrfToken()
    vi.restoreAllMocks()
  })

  it('renders real dashboard metrics, program distribution, and recent activity', async () => {
    vi.spyOn(globalThis, 'fetch').mockImplementation(async (input) => {
      const url = String(input)
      if (url === '/api/auth/me') return jsonResponse(ADMIN_USER)
      if (url === '/api/dashboard') return jsonResponse(DASHBOARD_DATA)
      throw new Error(`Unexpected fetch: ${url}`)
    })

    renderAt('/')

    const kpis = await screen.findByLabelText('Métricas principales')
    expect(within(kpis).getByText('12')).toBeInTheDocument()
    expect(within(kpis).getByText('8')).toBeInTheDocument()
    expect(within(kpis).getByText('2')).toBeInTheDocument()
    expect(within(kpis).getByText('1')).toBeInTheDocument()

    const distribution = screen.getByLabelText('Distribución por programa académico')
    expect(within(distribution).getByText('9 (75%)')).toBeInTheDocument()
    expect(within(distribution).getByText('3 (25%)')).toBeInTheDocument()

    expect(screen.getByText('Ada Lovelace')).toBeInTheDocument()
    expect(screen.getByText('CRD-2026-0012')).toBeInTheDocument()
  })

  it('shows error state when dashboard fails to load', async () => {
    vi.spyOn(globalThis, 'fetch').mockImplementation(async (input) => {
      const url = String(input)
      if (url === '/api/auth/me') return jsonResponse(ADMIN_USER)
      if (url === '/api/dashboard') return jsonResponse({ error: 'Database unavailable.' }, 500)
      throw new Error(`Unexpected fetch: ${url}`)
    })

    renderAt('/')
    expect(await screen.findByRole('alert')).toHaveTextContent('Database unavailable.')
  })

  it('filters audit history for Admin and hides restricted options for Registrar (D-009)', async () => {
    const requestedUrls: string[] = []
    vi.spyOn(globalThis, 'fetch').mockImplementation(async (input) => {
      const url = String(input)
      requestedUrls.push(url)
      if (url === '/api/auth/me') return jsonResponse(REGISTRAR_USER)
      if (url.startsWith('/api/audit')) {
        const paged: PagedResponse<AuditLogItem> = {
          items: AUDIT_ITEMS,
          page: 1,
          pageSize: 20,
          totalCount: 1,
          totalPages: 1,
        }
        return jsonResponse(paged)
      }
      throw new Error(`Unexpected fetch: ${url}`)
    })

    const user = userEvent.setup()
    renderAt('/audit')

    expect(await screen.findByRole('heading', { name: 'Historial de auditoría' })).toBeInTheDocument()

    // Registrar does NOT see User entity or CredentialVerified action filter options
    const entitySelect = screen.getByLabelText('Entidad')
    expect(within(entitySelect).queryByText(/Usuarios/i)).not.toBeInTheDocument()

    const actionSelect = screen.getByLabelText('Acción')
    expect(within(actionSelect).queryByText('CredentialVerified')).not.toBeInTheDocument()

    await user.selectOptions(entitySelect, 'Credential')
    await waitFor(() => {
      expect(requestedUrls.some((u) => u.includes('entityType=Credential'))).toBe(true)
    })

    // Expand JSON payload details
    await user.click(screen.getByRole('button', { name: 'Ver valores' }))
    expect(screen.getAllByText(/\{"credentialNumber":"CRD-2026-0012"\}/).length).toBeGreaterThan(0)
  })
})
