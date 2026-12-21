import { render, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter } from 'react-router'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import App from '../../App'
import { resetCsrfToken } from '../../services/api'
import type { CurrentUser } from '../../types/auth'
import type { CredentialCardPreview } from '../../types/credentials'

const REGISTRAR_USER: CurrentUser = {
  id: 'u-reg',
  email: 'registrar@northbridge.edu',
  fullName: 'Rosa Registrar',
  role: 'Registrar',
}

const VERIFIER_USER: CurrentUser = {
  id: 'u-ver',
  email: 'verifier@northbridge.edu',
  fullName: 'Valeria Verifier',
  role: 'Verifier',
}

const CARD_PREVIEW: CredentialCardPreview = {
  credentialId: 'cred-1',
  studentId: 'stu-1',
  institutionName: 'Northbridge Institute',
  hasInstitutionLogo: true,
  institutionLogoUrl: '/api/institution-settings/logo',
  verificationInstructions: 'Verification must be performed by authorized institutional staff who must sign in to StudentID.',
  studentFirstName: 'Ada',
  studentLastName: 'Lovelace',
  studentCode: 'STU-2026-0001',
  programCode: 'CS-101',
  programName: 'Computer Science',
  hasPhoto: true,
  studentPhotoUrl: '/api/students/stu-1/photo',
  credentialNumber: 'CRD-2026-0001',
  issuedAt: '2026-02-01T00:00:00Z',
  expiresAt: '2027-02-01T00:00:00Z',
  status: 'Active',
  effectiveStatus: 'Active',
  qrCodeUrl: '/api/credentials/cred-1/qr?format=svg',
  pdfDownloadUrl: '/api/credentials/cred-1/pdf',
  cardWidthMm: 85.6,
  cardHeightMm: 53.98,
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

describe('ID Card Studio flows (Sprint 6)', () => {
  beforeEach(() => {
    resetCsrfToken()
    vi.restoreAllMocks()
  })

  it('renders front and back CR80 previews, switches sides, and exports PDF', async () => {
    let pdfFetched = false
    vi.spyOn(globalThis, 'fetch').mockImplementation(async (input) => {
      const url = String(input)
      if (url === '/api/auth/me') return jsonResponse(REGISTRAR_USER)
      if (url === '/api/credentials/cred-1/card') return jsonResponse(CARD_PREVIEW)
      if (url === '/api/credentials/cred-1/pdf') {
        pdfFetched = true
        return new Response(new Uint8Array([0x25, 0x50, 0x44, 0x46]), {
          status: 200,
          headers: {
            'Content-Type': 'application/pdf',
            'Content-Disposition': 'attachment; filename="CRD-2026-0001.pdf"',
          },
        })
      }
      throw new Error(`Unexpected fetch: ${url}`)
    })

    const createObjectUrlSpy = vi.spyOn(URL, 'createObjectURL').mockReturnValue('blob:mock-pdf')
    const revokeObjectUrlSpy = vi.spyOn(URL, 'revokeObjectURL').mockImplementation(() => {})
    const clickSpy = vi.spyOn(HTMLAnchorElement.prototype, 'click').mockImplementation(() => {})

    const user = userEvent.setup()
    renderAt('/credentials/cred-1/card')

    const front = await screen.findByLabelText('Frente de la credencial')
    const back = screen.getByLabelText('Reverso de la credencial')

    expect(within(front).getByText('Ada Lovelace')).toBeInTheDocument()
    expect(within(front).getByText('STU-2026-0001')).toBeInTheDocument()
    expect(within(front).getByAltText('Logotipo de Northbridge Institute')).toHaveAttribute(
      'src',
      '/api/institution-settings/logo',
    )
    expect(within(front).getByAltText('Fotografía de Ada Lovelace')).toHaveAttribute(
      'src',
      '/api/students/stu-1/photo',
    )

    expect(within(back).getByText('CRD-2026-0001')).toBeInTheDocument()
    expect(within(back).getByAltText('Código QR de CRD-2026-0001')).toHaveAttribute(
      'src',
      '/api/credentials/cred-1/qr?format=svg',
    )

    // Switch to front-only and back-only previews
    await user.click(screen.getByRole('button', { name: 'Solo frente' }))
    expect(screen.queryByLabelText('Reverso de la credencial')).not.toBeInTheDocument()

    await user.click(screen.getByRole('button', { name: 'Solo reverso' }))
    expect(screen.queryByLabelText('Frente de la credencial')).not.toBeInTheDocument()
    expect(screen.getByLabelText('Reverso de la credencial')).toBeInTheDocument()

    // Export PDF triggers authenticated download
    await user.click(screen.getByRole('button', { name: 'Exportar PDF' }))
    expect(pdfFetched).toBe(true)
    expect(createObjectUrlSpy).toHaveBeenCalledTimes(1)
    expect(clickSpy).toHaveBeenCalledTimes(1)
    expect(revokeObjectUrlSpy).toHaveBeenCalledTimes(1)
  })

  it('blocks Verifier from accessing ID Card Studio with HTTP 403', async () => {
    vi.spyOn(globalThis, 'fetch').mockImplementation(async (input) => {
      if (String(input) === '/api/auth/me') return jsonResponse(VERIFIER_USER)
      throw new Error(`Unexpected fetch: ${String(input)}`)
    })

    renderAt('/credentials/cred-1/card')
    expect(await screen.findByRole('heading', { name: 'Acceso denegado' })).toBeInTheDocument()
  })
})
