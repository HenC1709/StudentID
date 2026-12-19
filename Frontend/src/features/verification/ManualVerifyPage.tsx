import { useState, type FormEvent } from 'react'
import { ApiError, verifyCredentialByNumber, verifyCredentialByToken } from '../../services/api'
import type { VerificationResponse } from '../../types/verification'
import { VerificationResultCard } from './VerificationResultCard'

const CREDENTIAL_NUMBER_REGEX = /^CRD-\d{4}-\d{4,}$/i

function extractTokenIfUrl(rawInput: string): string {
  const trimmed = rawInput.trim()
  const match = trimmed.match(/\/verify\/([^/?#]+)/i)
  return match ? decodeURIComponent(match[1]) : trimmed
}

export function ManualVerifyPage() {
  const [query, setQuery] = useState('')
  const [inputError, setInputError] = useState<string | null>(null)
  const [serverError, setServerError] = useState<string | null>(null)
  const [submitting, setSubmitting] = useState(false)
  const [result, setResult] = useState<VerificationResponse | null>(null)

  async function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const normalized = extractTokenIfUrl(query)

    if (!normalized) {
      setInputError('Ingresa un número de credencial (CRD-YYYY-NNNN) o un token de verificación.')
      return
    }

    setInputError(null)
    setServerError(null)
    setSubmitting(true)

    try {
      const response = CREDENTIAL_NUMBER_REGEX.test(normalized)
        ? await verifyCredentialByNumber(normalized)
        : await verifyCredentialByToken(normalized)
      setResult(response)
    } catch (err) {
      setResult(null)
      setServerError(err instanceof ApiError ? err.message : 'No se pudo completar la verificación.')
    } finally {
      setSubmitting(false)
    }
  }

  return (
    <div className="max-w-2xl space-y-6">
      <header>
        <h1 className="text-2xl font-semibold tracking-tight text-primary">
          Verificación de credenciales
        </h1>
        <p className="mt-1 text-sm text-muted">
          Ingresa un número de credencial (por ejemplo <span className="font-mono">CRD-2026-0001</span>), un
          token opaco o pega la URL de verificación del código QR.
        </p>
      </header>

      <section className="rounded-md border border-border bg-surface p-5">
        <form onSubmit={handleSubmit} noValidate className="space-y-4">
          <div>
            <label htmlFor="manual-verify-input" className="block text-sm font-medium text-primary">
              Número de credencial o token
            </label>
            <div className="mt-1.5 flex flex-col gap-3 sm:flex-row">
              <input
                id="manual-verify-input"
                type="text"
                placeholder="CRD-2026-0001 o token de verificación"
                value={query}
                onChange={(e) => setQuery(e.target.value)}
                disabled={submitting}
                aria-invalid={inputError ? 'true' : 'false'}
                className="block w-full flex-1 rounded-md border border-border bg-surface px-3 py-2 text-sm text-ink focus:border-accent focus:outline-none"
              />
              <button
                type="submit"
                disabled={submitting}
                className="rounded-md bg-primary px-5 py-2 text-sm font-medium text-surface hover:opacity-90 disabled:cursor-not-allowed disabled:opacity-60"
              >
                {submitting ? 'Verificando…' : 'Verificar'}
              </button>
            </div>
            {inputError && <p className="mt-1.5 text-xs text-danger">{inputError}</p>}
          </div>
        </form>
      </section>

      {serverError && (
        <div role="alert" className="rounded-md border border-danger/30 bg-danger/5 px-4 py-3 text-sm text-danger">
          {serverError}
        </div>
      )}

      {result && <VerificationResultCard result={result} />}
    </div>
  )
}
