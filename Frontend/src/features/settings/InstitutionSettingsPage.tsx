import { useEffect, useState } from 'react'
import { ApiError, fetchInstitutionSettings } from '../../services/api'
import type { InstitutionSettings } from '../../types/auth'

type LoadState =
  | { kind: 'loading' }
  | { kind: 'loaded'; data: InstitutionSettings }
  | { kind: 'error'; message: string }

export function InstitutionSettingsPage() {
  const [state, setState] = useState<LoadState>({ kind: 'loading' })

  useEffect(() => {
    const controller = new AbortController()

    fetchInstitutionSettings(controller.signal)
      .then((data) => {
        if (!controller.signal.aborted) {
          setState({ kind: 'loaded', data })
        }
      })
      .catch((error: unknown) => {
        if (controller.signal.aborted) {
          return
        }
        const message =
          error instanceof ApiError ? error.message : 'No se pudo cargar la configuración.'
        setState({ kind: 'error', message })
      })

    return () => controller.abort()
  }, [])

  return (
    <div className="space-y-6">
      <header>
        <h1 className="text-2xl font-semibold tracking-tight text-primary">
          Configuración institucional
        </h1>
        <p className="mt-1 text-sm text-muted">
          Lectura restringida a administradores (edición programada para el Sprint 7).
        </p>
      </header>

      {state.kind === 'loading' && (
        <p role="status" className="text-sm text-muted">
          Cargando configuración…
        </p>
      )}

      {state.kind === 'error' && (
        <div
          role="alert"
          className="rounded-md border border-danger/30 bg-danger/5 px-4 py-3 text-sm text-danger"
        >
          {state.message}
        </div>
      )}

      {state.kind === 'loaded' && (
        <section className="rounded-md border border-border bg-surface px-5 py-2">
          <dl className="divide-y divide-border text-sm">
            <div className="flex flex-wrap justify-between gap-2 py-3">
              <dt className="text-muted">Institución</dt>
              <dd className="font-medium text-primary">{state.data.institutionName}</dd>
            </div>
            <div className="flex flex-wrap justify-between gap-2 py-3">
              <dt className="text-muted">Vigencia predeterminada de credenciales</dt>
              <dd className="font-medium text-primary">
                {state.data.defaultCredentialValidityMonths} meses
              </dd>
            </div>
            <div className="py-3">
              <dt className="text-muted">Instrucciones de verificación</dt>
              <dd className="mt-1 text-ink">{state.data.verificationInstructions}</dd>
            </div>
            <div className="flex flex-wrap justify-between gap-2 py-3">
              <dt className="text-muted">Última actualización (UTC)</dt>
              <dd className="font-medium text-ink">
                {new Date(state.data.updatedAt).toISOString()}
              </dd>
            </div>
          </dl>
        </section>
      )}
    </div>
  )
}
