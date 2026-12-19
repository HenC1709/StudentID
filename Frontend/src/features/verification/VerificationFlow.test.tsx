import { render, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter } from 'react-router'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import App from '../../App'
import { resetCsrfToken } from '../../services/api'
import type { CurrentUser } from '../../types/auth'
import type { VerificationOutcome, VerificationResponse } from '../../types/verification'

const VERIFIER_USER: CurrentUser = {
  id: 'u-ver',
  email: 'verifier@northbridge.edu',
  fullName: 'Valeria Verifier',
  role: 'Verifier',
}

function buildResponse(outcome: VerificationOutcome): VerificationResponse {
  if (outcome === 'not_found') {
    return {
      outcome,
      isValid: false,
      checkedAt: '2026-12-19T22:00:00Z',
      credential: null,
    }
  }

  return {
    outcome,
    isValid: outcome === 'valid',
    checkedAt: '2026-12-19T22:00:00Z',
    credential: {
      firstName: 'Ada',
      lastName: 'Lovelace',
      studentCode: 'STU-2026-0001',
      institutionName: 'Northbridge Institute',
      programName: 'Computer Science',
      credentialNumber: 'CRD-2026-0001',
      status:
        outcome === 'expired'
          ? 'Expired'
          : outcome === 'suspended'
            ? 'Suspended'
            : outcome === 'revoked'
              ? 'Revoked'
              : 'Active',
      expiresAt: '2027-01-01T00:00:00Z',
      hasPhoto: true,
      photoUrl: '/api/verify/credentials/CRD-2026-0001/photo',
    },
  }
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

describe('Authenticated verification flows (Sprint 5)', () => {
  beforeEach(() => {
    resetCsrfToken()
    vi.restoreAllMocks()
  })

  it.each([
    ['valid', 'Credencial válida'],
    ['expired', 'Credencial expirada'],
    ['suspended', 'Credencial suspendida'],
    ['revoked', 'Credencial revocada'],
    ['student_inactive', 'Estudiante inactivo — No válida'],
    ['not_found', 'Credencial no encontrada'],
  ] as const)('renders %s verification outcome on /verify/:token', async (outcome, expectedHeading) => {
    vi.spyOn(globalThis, 'fetch').mockImplementation(async (input) => {
      const url = String(input)
      if (url === '/api/auth/me') return jsonResponse(VERIFIER_USER)
      if (url === '/api/verify/OpaqueToken1234567890') return jsonResponse(buildResponse(outcome))
      throw new Error(`Unexpected fetch: ${url}`)
    })

    renderAt('/verify/OpaqueToken1234567890')

    const card = await screen.findByLabelText('Resultado de verificación')
    expect(within(card).getByText(expectedHeading)).toBeInTheDocument()
    if (outcome !== 'not_found') {
      expect(within(card).getByText('Ada Lovelace')).toBeInTheDocument()
      expect(within(card).getByText('Northbridge Institute')).toBeInTheDocument()
      expect(within(card).getByAltText('Fotografía de Ada Lovelace')).toHaveAttribute(
        'src',
        '/api/verify/credentials/CRD-2026-0001/photo',
      )
    }
  })

  it('dispatches manual verification to by-number or token endpoint and validates empty input', async () => {
    const calledUrls: string[] = []
    vi.spyOn(globalThis, 'fetch').mockImplementation(async (input) => {
      const url = String(input)
      calledUrls.push(url)
      if (url === '/api/auth/me') return jsonResponse(VERIFIER_USER)
      if (url === '/api/verify/by-number/CRD-2026-0001') return jsonResponse(buildResponse('valid'))
      if (url === '/api/verify/OpaqueManualToken_12345678') return jsonResponse(buildResponse('suspended'))
      throw new Error(`Unexpected fetch: ${url}`)
    })

    const user = userEvent.setup()
    renderAt('/verify')

    await screen.findByRole('heading', { name: 'Verificación de credenciales' })

    // Empty submit shows validation message
    await user.click(screen.getByRole('button', { name: 'Verificar' }))
    expect(
      screen.getByText('Ingresa un número de credencial (CRD-YYYY-NNNN) o un token de verificación.'),
    ).toBeInTheDocument()

    // Credential number routes to /api/verify/by-number/{number}
    const input = screen.getByLabelText('Número de credencial o token')
    await user.type(input, 'CRD-2026-0001')
    await user.click(screen.getByRole('button', { name: 'Verificar' }))
    expect(await screen.findByText('Credencial válida')).toBeInTheDocument()
    expect(calledUrls).toContain('/api/verify/by-number/CRD-2026-0001')

    // Full pasted QR URL extracts opaque token and routes to /api/verify/{token}
    await user.clear(input)
    await user.type(input, 'http://localhost:5173/verify/OpaqueManualToken_12345678')
    await user.click(screen.getByRole('button', { name: 'Verificar' }))
    expect(await screen.findByText('Credencial suspendida')).toBeInTheDocument()
    expect(calledUrls).toContain('/api/verify/OpaqueManualToken_12345678')
  })

  it('displays server 400 and 429 errors on verification failure', async () => {
    vi.spyOn(globalThis, 'fetch').mockImplementation(async (input) => {
      const url = String(input)
      if (url === '/api/auth/me') return jsonResponse(VERIFIER_USER)
      if (url === '/api/verify/too-short') return jsonResponse({ error: 'Malformed verification token.' }, 400)
      if (url === '/api/verify/RateLimitedToken_12345678') {
        return jsonResponse({ error: 'Too many verification requests.' }, 429)
      }
      throw new Error(`Unexpected fetch: ${url}`)
    })

    const user = userEvent.setup()
    renderAt('/verify')
    await screen.findByRole('heading', { name: 'Verificación de credenciales' })

    const input = screen.getByLabelText('Número de credencial o token')
    await user.type(input, 'too-short')
    await user.click(screen.getByRole('button', { name: 'Verificar' }))
    expect(await screen.findByRole('alert')).toHaveTextContent('Malformed verification token.')

    await user.clear(input)
    await user.type(input, 'RateLimitedToken_12345678')
    await user.click(screen.getByRole('button', { name: 'Verificar' }))
    expect(await screen.findByRole('alert')).toHaveTextContent('Too many verification requests.')
  })
})
