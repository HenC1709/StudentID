import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter } from 'react-router'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import App from '../../App'
import { resetCsrfToken } from '../../services/api'
import type { CurrentUser } from '../../types/auth'
import type { AcademicProgram, PagedResponse, StudentDetail, StudentListItem } from '../../types/students'

const ADMIN_USER: CurrentUser = {
  id: 'u-admin',
  email: 'admin@northbridge.edu',
  fullName: 'Ada Admin',
  role: 'Admin',
}

const PROGRAMS: AcademicProgram[] = [
  {
    id: 'prog-cs',
    code: 'CS-101',
    name: 'Computer Science',
    isActive: true,
    createdAt: '2026-01-01T00:00:00Z',
    updatedAt: '2026-01-01T00:00:00Z',
  },
  {
    id: 'prog-art',
    code: 'ART-101',
    name: 'Fine Arts',
    isActive: true,
    createdAt: '2026-01-01T00:00:00Z',
    updatedAt: '2026-01-01T00:00:00Z',
  },
]

const SAMPLE_STUDENT: StudentDetail = {
  id: 'stu-1',
  studentCode: 'STU-2026-0001',
  firstName: 'Ada',
  lastName: 'Lovelace',
  documentNumber: 'DOC-1001',
  email: 'ada@northbridge.edu',
  phone: '+1-555-0100',
  hasPhoto: false,
  photoUrl: null,
  programId: 'prog-cs',
  programCode: 'CS-101',
  programName: 'Computer Science',
  enrollmentDate: '2026-02-01T00:00:00Z',
  isActive: true,
  deactivatedAt: null,
  currentCredentialStatus: 'None',
  createdAt: '2026-02-01T00:00:00Z',
  updatedAt: '2026-02-01T00:00:00Z',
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

describe('Student Management flows (Sprint 3)', () => {
  beforeEach(() => {
    resetCsrfToken()
    vi.restoreAllMocks()
  })

  it('lists students, applies search/program/credential filters, and handles empty state', async () => {
    const requestedUrls: string[] = []
    vi.spyOn(globalThis, 'fetch').mockImplementation(async (input) => {
      const url = String(input)
      requestedUrls.push(url)
      if (url === '/api/auth/me') return jsonResponse(ADMIN_USER)
      if (url.startsWith('/api/programs')) return jsonResponse(PROGRAMS)
      if (url.startsWith('/api/students')) {
        if (url.includes('search=nobody')) {
          const empty: PagedResponse<StudentListItem> = {
            items: [],
            page: 1,
            pageSize: 10,
            totalCount: 0,
            totalPages: 0,
          }
          return jsonResponse(empty)
        }
        const paged: PagedResponse<StudentListItem> = {
          items: [SAMPLE_STUDENT],
          page: 1,
          pageSize: 10,
          totalCount: 1,
          totalPages: 1,
        }
        return jsonResponse(paged)
      }
      throw new Error(`Unexpected fetch: ${url}`)
    })

    const user = userEvent.setup()
    renderAt('/students')

    expect(await screen.findAllByText('Ada Lovelace')).toHaveLength(2)
    expect(screen.getAllByText('Sin credencial').length).toBeGreaterThan(0)

    await user.selectOptions(screen.getByLabelText('Programa académico'), 'prog-cs')
    await user.selectOptions(screen.getByLabelText('Estado de credencial'), 'Expired')

    await waitFor(() => {
      expect(
        requestedUrls.some(
          (u) => u.includes('programId=prog-cs') && u.includes('credentialStatus=Expired'),
        ),
      ).toBe(true)
    })

    await user.type(screen.getByLabelText('Buscar'), 'nobody')
    expect(await screen.findByText('No se encontraron estudiantes')).toBeInTheDocument()
  })

  it('validates student creation form and surfaces 409 duplicate document error', async () => {
    let postCount = 0
    vi.spyOn(globalThis, 'fetch').mockImplementation(async (input, init) => {
      const url = String(input)
      if (url === '/api/auth/me') return jsonResponse(ADMIN_USER)
      if (url.startsWith('/api/programs')) return jsonResponse(PROGRAMS)
      if (url === '/api/auth/csrf') return jsonResponse({ token: 'csrf-1' })
      if (url === '/api/students' && init?.method === 'POST') {
        postCount += 1
        if (postCount === 1) {
          return jsonResponse({ error: 'A student with this document number already exists.' }, 409)
        }
        return jsonResponse(SAMPLE_STUDENT, 201)
      }
      if (url === `/api/students/${SAMPLE_STUDENT.id}`) {
        return jsonResponse(SAMPLE_STUDENT)
      }
      if (url === `/api/students/${SAMPLE_STUDENT.id}/credentials`) {
        return jsonResponse([])
      }
      throw new Error(`Unexpected fetch: ${url}`)
    })

    const user = userEvent.setup()
    renderAt('/students/new')

    await screen.findByRole('heading', { name: 'Registrar estudiante' })
    await user.click(screen.getByRole('button', { name: 'Registrar estudiante' }))

    expect(screen.getByText('El nombre es obligatorio.')).toBeInTheDocument()
    expect(screen.getByText('El apellido es obligatorio.')).toBeInTheDocument()
    expect(screen.getByText('El número de documento es obligatorio.')).toBeInTheDocument()
    expect(screen.getByText('Ingresa un correo electrónico válido.')).toBeInTheDocument()
    expect(postCount).toBe(0)

    await user.type(screen.getByLabelText('Nombre'), 'Ada')
    await user.type(screen.getByLabelText('Apellido'), 'Lovelace')
    await user.type(screen.getByLabelText('Número de documento'), 'DOC-1001')
    await user.type(screen.getByLabelText('Correo electrónico'), 'ada@northbridge.edu')
    await user.click(screen.getByRole('button', { name: 'Registrar estudiante' }))

    expect(await screen.findByRole('alert')).toHaveTextContent(
      'A student with this document number already exists.',
    )

    // Retry succeeds and navigates to detail view
    await user.click(screen.getByRole('button', { name: 'Registrar estudiante' }))
    expect(await screen.findByRole('heading', { name: 'Ada Lovelace' })).toBeInTheDocument()
  })

  it('edits an existing student and navigates to updated detail', async () => {
    const updatedStudent: StudentDetail = { ...SAMPLE_STUDENT, lastName: 'Byron' }
    let putCalled = false

    vi.spyOn(globalThis, 'fetch').mockImplementation(async (input, init) => {
      const url = String(input)
      if (url === '/api/auth/me') return jsonResponse(ADMIN_USER)
      if (url.startsWith('/api/programs')) return jsonResponse(PROGRAMS)
      if (url === '/api/auth/csrf') return jsonResponse({ token: 'csrf-edit' })
      if (url === `/api/students/${SAMPLE_STUDENT.id}` && init?.method === 'PUT') {
        putCalled = true
        return jsonResponse(updatedStudent)
      }
      if (url === `/api/students/${SAMPLE_STUDENT.id}`) {
        return jsonResponse(putCalled ? updatedStudent : SAMPLE_STUDENT)
      }
      if (url === `/api/students/${SAMPLE_STUDENT.id}/credentials`) {
        return jsonResponse([])
      }
      throw new Error(`Unexpected fetch: ${url}`)
    })

    const user = userEvent.setup()
    renderAt(`/students/${SAMPLE_STUDENT.id}/edit`)

    const lastNameInput = await screen.findByLabelText('Apellido')
    expect(lastNameInput).toHaveValue('Lovelace')

    await user.clear(lastNameInput)
    await user.type(lastNameInput, 'Byron')
    await user.click(screen.getByRole('button', { name: 'Guardar cambios' }))

    expect(await screen.findByRole('heading', { name: 'Ada Byron' })).toBeInTheDocument()
    expect(putCalled).toBe(true)
  })

  it('requires explicit confirmation before deactivating a student', async () => {
    let deactivateCalls = 0
    const deactivatedStudent: StudentDetail = {
      ...SAMPLE_STUDENT,
      isActive: false,
      deactivatedAt: '2026-12-19T22:00:00Z',
    }

    vi.spyOn(globalThis, 'fetch').mockImplementation(async (input, init) => {
      const url = String(input)
      if (url === '/api/auth/me') return jsonResponse(ADMIN_USER)
      if (url === '/api/auth/csrf') return jsonResponse({ token: 'csrf-deact' })
      if (url === `/api/students/${SAMPLE_STUDENT.id}`) return jsonResponse(SAMPLE_STUDENT)
      if (url === `/api/students/${SAMPLE_STUDENT.id}/credentials`) return jsonResponse([])
      if (url === `/api/students/${SAMPLE_STUDENT.id}/deactivate` && init?.method === 'POST') {
        deactivateCalls += 1
        return jsonResponse(deactivatedStudent)
      }
      throw new Error(`Unexpected fetch: ${url}`)
    })

    const user = userEvent.setup()
    renderAt(`/students/${SAMPLE_STUDENT.id}`)

    await screen.findByRole('heading', { name: 'Ada Lovelace' })
    await user.click(screen.getByRole('button', { name: 'Desactivar estudiante' }))

    // Not called before confirming
    expect(deactivateCalls).toBe(0)
    expect(screen.getByText(/¿Confirmas la desactivación de Ada Lovelace\?/i)).toBeInTheDocument()

    await user.click(screen.getByRole('button', { name: 'Sí, desactivar' }))

    expect(await screen.findByText('Estudiante inactivo')).toBeInTheDocument()
    expect(deactivateCalls).toBe(1)
  })
})
