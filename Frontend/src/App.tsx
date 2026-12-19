import { useEffect, useState } from 'react'

type HealthState =
  | { kind: 'loading' }
  | { kind: 'ok'; status: string }
  | { kind: 'error'; message: string }

interface HealthResponse {
  status: string
}

function StatusRow({ label, value, tone }: { label: string; value: string; tone?: 'success' | 'danger' | 'muted' }) {
  const toneClass =
    tone === 'success'
      ? 'text-success'
      : tone === 'danger'
        ? 'text-danger'
        : 'text-ink'

  return (
    <div className="flex flex-wrap items-center justify-between gap-2 border-t border-border py-3 text-sm first:border-t-0">
      <dt className="text-muted">{label}</dt>
      <dd className={`font-medium ${toneClass}`}>{value}</dd>
    </div>
  )
}

export default function App() {
  const [health, setHealth] = useState<HealthState>({ kind: 'loading' })

  useEffect(() => {
    const controller = new AbortController()

    fetch('/api/health', { signal: controller.signal })
      .then(async (response) => {
        if (!response.ok) {
          throw new Error(`HTTP ${response.status}`)
        }
        const data = (await response.json()) as HealthResponse
        setHealth({ kind: 'ok', status: data.status })
      })
      .catch((error: unknown) => {
        if (controller.signal.aborted) {
          return
        }
        const message = error instanceof Error ? error.message : 'No disponible'
        setHealth({ kind: 'error', message })
      })

    return () => controller.abort()
  }, [])

  const apiValue =
    health.kind === 'loading'
      ? 'Comprobando…'
      : health.kind === 'ok'
        ? `Disponible (${health.status})`
        : `Sin conexión (${health.message})`

  const apiTone =
    health.kind === 'ok' ? 'success' : health.kind === 'error' ? 'danger' : 'muted'

  return (
    <main className="mx-auto flex min-h-screen w-full max-w-2xl flex-col justify-center px-4 py-12 sm:px-6">
      <header className="mb-8">
        <p className="text-xs font-medium tracking-wider text-accent uppercase">
          Northbridge Institute
        </p>
        <h1 className="mt-2 text-2xl font-semibold tracking-tight text-primary sm:text-3xl">
          StudentID
        </h1>
        <p className="mt-2 text-sm text-muted">
          Sistema de gestión y verificación de credenciales estudiantiles. Base técnica del Sprint 0.
        </p>
      </header>

      <section
        aria-label="Estado del sistema"
        className="rounded-md border border-border bg-surface px-5 py-2"
      >
        <dl>
          <StatusRow label="Frontend" value="Activo" tone="success" />
          <StatusRow label="API (/api/health)" value={apiValue} tone={apiTone} />
          <StatusRow label="Fase actual" value="Sprint 0 — Foundation" />
        </dl>
      </section>
    </main>
  )
}
