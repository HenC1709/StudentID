import { useEffect, useState } from 'react'
import { Link } from 'react-router'
import { useAuth } from '../../context/authContext'
import { ApiError, getDashboard } from '../../services/api'
import type { DashboardSummary } from '../../types/dashboard'

const ACTION_LABELS: Record<string, string> = {
  CredentialIssued: 'Credencial emitida',
  CredentialRenewed: 'Credencial renovada',
  CredentialSuspended: 'Credencial suspendida',
  CredentialReactivated: 'Credencial reactivada',
  CredentialRevoked: 'Credencial revocada',
}

export function DashboardPage() {
  const { user } = useAuth()
  const [summary, setSummary] = useState<DashboardSummary | null>(null)
  const [loaded, setLoaded] = useState(false)
  const [error, setError] = useState<string | null>(null)

  useEffect(() => {
    const controller = new AbortController()

    getDashboard(controller.signal)
      .then((data) => {
        if (!controller.signal.aborted) {
          setSummary(data)
          setError(null)
          setLoaded(true)
        }
      })
      .catch((err: unknown) => {
        if (!controller.signal.aborted) {
          setError(err instanceof ApiError ? err.message : 'No se pudieron cargar las métricas.')
          setLoaded(true)
        }
      })

    return () => controller.abort()
  }, [])

  const loading = !loaded

  return (
    <div className="space-y-6">
      <header className="flex flex-wrap items-start justify-between gap-4">
        <div>
          <h1 className="text-2xl font-semibold tracking-tight text-primary">Panel institucional</h1>
          <p className="mt-1 text-sm text-muted">
            Resumen operativo en tiempo real{user ? ` · ${user.fullName} (${user.role})` : ''}.
          </p>
        </div>
        <div className="flex flex-wrap gap-2">
          <Link
            to="/students/new"
            className="rounded-md bg-primary px-4 py-2 text-sm font-medium text-surface hover:opacity-90"
          >
            Nuevo estudiante
          </Link>
          <Link
            to="/credentials"
            className="rounded-md border border-border bg-surface px-3.5 py-2 text-sm font-medium text-primary hover:bg-background"
          >
            Gestionar credenciales
          </Link>
        </div>
      </header>

      {loading && (
        <p role="status" className="text-sm text-muted">
          Cargando métricas del sistema…
        </p>
      )}

      {error && (
        <div role="alert" className="rounded-md border border-danger/30 bg-danger/5 px-4 py-3 text-sm text-danger">
          {error}
        </div>
      )}

      {!loading && !error && summary && (
        <>
          <section
            aria-label="Métricas principales"
            className="grid grid-cols-2 divide-y divide-border rounded-md border border-border bg-surface sm:divide-y-0 lg:grid-cols-4 lg:divide-x"
          >
            <Link to="/students" className="block p-5 hover:bg-background/50">
              <p className="text-xs font-medium text-muted">Total estudiantes</p>
              <p className="mt-2 text-3xl font-semibold tracking-tight text-primary">
                {summary.totalStudents}
              </p>
              <p className="mt-1 text-xs text-muted">{summary.activeStudents} activos</p>
            </Link>

            <Link to="/credentials" className="block p-5 hover:bg-background/50">
              <p className="text-xs font-medium text-muted">Credenciales vigentes</p>
              <p className="mt-2 text-3xl font-semibold tracking-tight text-success">
                {summary.activeCredentials}
              </p>
              <p className="mt-1 text-xs text-muted">Solo credencial actual</p>
            </Link>

            <Link to="/credentials" className="block p-5 hover:bg-background/50">
              <p className="text-xs font-medium text-muted">Credenciales expiradas</p>
              <p className="mt-2 text-3xl font-semibold tracking-tight text-warning">
                {summary.expiredCredentials}
              </p>
              <p className="mt-1 text-xs text-muted">Requieren renovación</p>
            </Link>

            <Link to="/credentials" className="block p-5 hover:bg-background/50">
              <p className="text-xs font-medium text-muted">Credenciales suspendidas</p>
              <p className="mt-2 text-3xl font-semibold tracking-tight text-warning">
                {summary.suspendedCredentials}
              </p>
              <p className="mt-1 text-xs text-muted">No válidas en verificación</p>
            </Link>
          </section>

          <section
            aria-label="Distribución por programa académico"
            className="rounded-md border border-border bg-surface"
          >
            <div className="border-b border-border px-5 py-3.5">
              <h2 className="text-sm font-semibold text-primary">Distribución por programa académico</h2>
            </div>

            {summary.programDistribution.length === 0 ? (
              <p className="px-5 py-4 text-sm text-muted">
                No hay programas académicos registrados todavía.
              </p>
            ) : (
              <ul className="divide-y divide-border px-5 py-2">
                {summary.programDistribution.map((prog) => {
                  const pct =
                    summary.totalStudents > 0
                      ? Math.round((prog.studentCount / summary.totalStudents) * 100)
                      : 0
                  return (
                    <li key={prog.programId} className="space-y-1.5 py-3">
                      <div className="flex flex-wrap items-baseline justify-between gap-2 text-sm">
                        <span className="font-medium text-primary">
                          <span className="font-mono text-xs text-accent">{prog.programCode}</span>{' '}
                          {prog.programName}
                        </span>
                        <span className="text-xs font-medium text-muted">
                          {prog.studentCount} ({pct}%)
                        </span>
                      </div>
                      <div className="h-2 w-full overflow-hidden rounded-full bg-background">
                        <div
                          className="h-full rounded-full bg-accent"
                          style={{ width: `${pct}%` }}
                        />
                      </div>
                    </li>
                  )
                })}
              </ul>
            )}
          </section>

          <div className="grid gap-6 lg:grid-cols-2">
            <section
              aria-label="Estudiantes registrados recientemente"
              className="rounded-md border border-border bg-surface"
            >
              <div className="flex items-center justify-between border-b border-border px-5 py-3.5">
                <h2 className="text-sm font-semibold text-primary">Estudiantes recientes</h2>
                <Link to="/students" className="text-xs font-medium text-accent hover:underline">
                  Ver todos
                </Link>
              </div>

              {summary.recentStudents.length === 0 ? (
                <p className="px-5 py-4 text-sm text-muted">Aún no hay estudiantes registrados.</p>
              ) : (
                <ul className="divide-y divide-border">
                  {summary.recentStudents.map((student) => (
                    <li
                      key={student.id}
                      className="flex items-center justify-between gap-3 px-5 py-3 text-sm"
                    >
                      <div className="min-w-0">
                        <Link
                          to={`/students/${student.id}`}
                          className="block truncate font-medium text-primary hover:text-accent hover:underline"
                        >
                          {student.fullName}
                        </Link>
                        <p className="truncate text-xs text-muted">
                          <span className="font-mono">{student.studentCode}</span> · {student.programName}
                        </p>
                      </div>
                      <span className="shrink-0 text-xs text-muted">
                        {student.enrollmentDate.slice(0, 10)}
                      </span>
                    </li>
                  ))}
                </ul>
              )}
            </section>

            <section
              aria-label="Actividad reciente de credenciales"
              className="rounded-md border border-border bg-surface"
            >
              <div className="flex items-center justify-between border-b border-border px-5 py-3.5">
                <h2 className="text-sm font-semibold text-primary">Actividad reciente de credenciales</h2>
                <Link to="/audit" className="text-xs font-medium text-accent hover:underline">
                  Ver auditoría
                </Link>
              </div>

              {summary.recentCredentialActivity.length === 0 ? (
                <p className="px-5 py-4 text-sm text-muted">
                  Aún no hay actividad registrada sobre credenciales.
                </p>
              ) : (
                <ul className="divide-y divide-border">
                  {summary.recentCredentialActivity.map((item) => (
                    <li key={item.auditId} className="space-y-0.5 px-5 py-3 text-sm">
                      <div className="flex flex-wrap items-center justify-between gap-2">
                        <span className="font-medium text-primary">
                          {ACTION_LABELS[item.action] ?? item.action}
                          {item.credentialNumber ? (
                            <span className="ml-1.5 font-mono text-xs text-accent">
                              {item.credentialNumber}
                            </span>
                          ) : null}
                        </span>
                        <span className="text-xs text-muted">
                          {item.timestamp.slice(0, 16).replace('T', ' ')} UTC
                        </span>
                      </div>
                      <p className="text-xs text-muted">
                        Por: {item.actorFullName ?? item.actorEmail ?? 'Sistema'}
                      </p>
                    </li>
                  ))}
                </ul>
              )}
            </section>
          </div>
        </>
      )}
    </div>
  )
}
