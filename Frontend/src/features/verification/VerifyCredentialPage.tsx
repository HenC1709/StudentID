import { useEffect, useState } from 'react'
import { Link, useParams } from 'react-router'
import { ApiError, verifyCredentialByToken } from '../../services/api'
import type { VerificationResponse } from '../../types/verification'
import { VerificationResultCard } from './VerificationResultCard'

export function VerifyCredentialPage() {
  const { verificationToken } = useParams()
  const [result, setResult] = useState<VerificationResponse | null>(null)
  const [error, setError] = useState<string | null>(null)
  const [loadedToken, setLoadedToken] = useState<string | null>(null)

  const loading = Boolean(verificationToken) && loadedToken !== verificationToken

  useEffect(() => {
    if (!verificationToken) return
    const controller = new AbortController()

    verifyCredentialByToken(verificationToken, controller.signal)
      .then((data) => {
        if (!controller.signal.aborted) {
          setResult(data)
          setError(null)
          setLoadedToken(verificationToken)
        }
      })
      .catch((err: unknown) => {
        if (!controller.signal.aborted) {
          setResult(null)
          setError(err instanceof ApiError ? err.message : 'No se pudo verificar la credencial.')
          setLoadedToken(verificationToken)
        }
      })

    return () => controller.abort()
  }, [verificationToken])

  return (
    <div className="max-w-2xl space-y-6">
      <header className="flex flex-wrap items-start justify-between gap-3">
        <div>
          <h1 className="text-2xl font-semibold tracking-tight text-primary">
            Verificación de credencial
          </h1>
          <p className="mt-1 text-sm text-muted">
            Consulta autenticada contra el registro institucional de credenciales.
          </p>
        </div>
        <Link
          to="/verify"
          className="rounded-md border border-border bg-surface px-3.5 py-2 text-sm font-medium text-primary hover:bg-background"
        >
          Verificación manual
        </Link>
      </header>

      {loading && (
        <p role="status" className="text-sm text-muted">
          Verificando credencial…
        </p>
      )}

      {error && (
        <div role="alert" className="rounded-md border border-danger/30 bg-danger/5 px-4 py-3 text-sm text-danger">
          {error}
        </div>
      )}

      {!loading && !error && result && <VerificationResultCard result={result} />}
    </div>
  )
}
