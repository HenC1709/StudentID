import { useEffect, useState, type FormEvent } from 'react'
import { Link } from 'react-router'
import { ApiError, issueCredential, listCredentials, listStudents } from '../../services/api'
import type { CredentialRecord } from '../../types/credentials'
import type { PagedResponse, StudentListItem } from '../../types/students'
import { CredentialStatusBadge } from '../students/CredentialStatusBadge'
import { CredentialActions } from './CredentialActions'

const PAGE_SIZE = 10

export function CredentialsListPage() {
  const [search, setSearch] = useState('')
  const [effectiveStatus, setEffectiveStatus] = useState('')
  const [currentOnly, setCurrentOnly] = useState(false)
  const [page, setPage] = useState(1)
  const [refreshTick, setRefreshTick] = useState(0)

  const [data, setData] = useState<PagedResponse<CredentialRecord> | null>(null)
  const [loadedKey, setLoadedKey] = useState<string | null>(null)
  const [error, setError] = useState<string | null>(null)
  const [feedbackError, setFeedbackError] = useState<string | null>(null)
  const [feedbackSuccess, setFeedbackSuccess] = useState<string | null>(null)

  const [showIssueForm, setShowIssueForm] = useState(false)
  const [eligibleStudents, setEligibleStudents] = useState<StudentListItem[]>([])
  const [selectedStudentId, setSelectedStudentId] = useState('')
  const [customExpiresAt, setCustomExpiresAt] = useState('')
  const [issuing, setIssuing] = useState(false)

  const queryKey = `${search}|${effectiveStatus}|${currentOnly}|${page}|${refreshTick}`
  const loading = loadedKey !== queryKey

  useEffect(() => {
    const controller = new AbortController()

    listCredentials(
      {
        search,
        effectiveStatus: effectiveStatus || undefined,
        currentOnly,
        page,
        pageSize: PAGE_SIZE,
      },
      controller.signal,
    )
      .then((result) => {
        if (!controller.signal.aborted) {
          setData(result)
          setError(null)
          setLoadedKey(queryKey)
        }
      })
      .catch((err: unknown) => {
        if (!controller.signal.aborted) {
          setError(err instanceof ApiError ? err.message : 'No se pudieron cargar las credenciales.')
          setLoadedKey(queryKey)
        }
      })

    return () => controller.abort()
  }, [search, effectiveStatus, currentOnly, page, queryKey])

  useEffect(() => {
    if (!showIssueForm) return
    const controller = new AbortController()

    listStudents({ isActive: 'true', page: 1, pageSize: 100 }, controller.signal)
      .then((res) => {
        if (controller.signal.aborted) return
        const eligible = res.items.filter(
          (s) => s.currentCredentialStatus === 'None' || s.currentCredentialStatus === 'Revoked',
        )
        setEligibleStudents(eligible)
        setSelectedStudentId((prev) =>
          eligible.some((s) => s.id === prev) ? prev : (eligible[0]?.id ?? ''),
        )
      })
      .catch(() => {
        if (!controller.signal.aborted) {
          setEligibleStudents([])
        }
      })

    return () => controller.abort()
  }, [showIssueForm, refreshTick])

  async function handleIssue(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (!selectedStudentId) {
      setFeedbackError('Selecciona un estudiante activo sin credencial vigente.')
      return
    }

    setFeedbackError(null)
    setFeedbackSuccess(null)
    setIssuing(true)

    try {
      const created = await issueCredential({
        studentId: selectedStudentId,
        expiresAt: customExpiresAt ? `${customExpiresAt}T23:59:59.000Z` : null,
      })
      setFeedbackSuccess(`Credencial ${created.credentialNumber} emitida correctamente.`)
      setCustomExpiresAt('')
      setShowIssueForm(false)
      setRefreshTick((n) => n + 1)
    } catch (err) {
      setFeedbackError(err instanceof ApiError ? err.message : 'No se pudo emitir la credencial.')
    } finally {
      setIssuing(false)
    }
  }

  return (
    <div className="space-y-6">
      <header className="flex flex-wrap items-start justify-between gap-4">
        <div>
          <h1 className="text-2xl font-semibold tracking-tight text-primary">Credenciales</h1>
          <p className="mt-1 text-sm text-muted">
            Emisión, renovación con preservación histórica, suspensión, reactivación y revocación.
          </p>
        </div>
        <button
          type="button"
          onClick={() => {
            setShowIssueForm((open) => !open)
            setFeedbackError(null)
          }}
          className="rounded-md bg-primary px-4 py-2 text-sm font-medium text-surface hover:opacity-90"
        >
          {showIssueForm ? 'Cerrar emisión' : 'Emitir credencial'}
        </button>
      </header>

      {feedbackError && (
        <div role="alert" className="rounded-md border border-danger/30 bg-danger/5 px-4 py-3 text-sm text-danger">
          {feedbackError}
        </div>
      )}
      {feedbackSuccess && (
        <div role="status" className="rounded-md border border-success/30 bg-success/10 px-4 py-3 text-sm text-success">
          {feedbackSuccess}
        </div>
      )}

      {showIssueForm && (
        <section aria-label="Emitir nueva credencial" className="rounded-md border border-border bg-surface p-5">
          <h2 className="text-sm font-semibold text-primary">Emitir nueva credencial</h2>
          <p className="mt-1 text-xs text-muted">
            Solo se listan estudiantes activos sin credencial vigente o suspendida. Si omites la fecha de
            vencimiento se aplica la vigencia configurada (1 año por defecto).
          </p>

          {eligibleStudents.length === 0 ? (
            <p className="mt-3 text-sm text-muted">
              No hay estudiantes activos elegibles para nueva emisión (puedes renovar credenciales existentes
              desde la tabla o registrar un estudiante en{' '}
              <Link to="/students/new" className="text-accent underline">
                Estudiantes
              </Link>
              ).
            </p>
          ) : (
            <form onSubmit={handleIssue} className="mt-4 grid gap-4 sm:grid-cols-[1fr_200px_auto] sm:items-end">
              <div>
                <label htmlFor="issue-student" className="block text-xs font-medium text-primary">
                  Estudiante
                </label>
                <select
                  id="issue-student"
                  value={selectedStudentId}
                  onChange={(e) => setSelectedStudentId(e.target.value)}
                  disabled={issuing}
                  className="mt-1 block w-full rounded-md border border-border bg-surface px-3 py-2 text-sm text-ink focus:border-accent focus:outline-none"
                >
                  {eligibleStudents.map((student) => (
                    <option key={student.id} value={student.id}>
                      {student.studentCode} — {student.firstName} {student.lastName}
                    </option>
                  ))}
                </select>
              </div>

              <div>
                <label htmlFor="issue-expires" className="block text-xs font-medium text-primary">
                  Vencimiento <span className="font-normal text-muted">(opcional)</span>
                </label>
                <input
                  id="issue-expires"
                  type="date"
                  value={customExpiresAt}
                  onChange={(e) => setCustomExpiresAt(e.target.value)}
                  disabled={issuing}
                  className="mt-1 block w-full rounded-md border border-border bg-surface px-3 py-2 text-sm text-ink focus:border-accent focus:outline-none"
                />
              </div>

              <button
                type="submit"
                disabled={issuing}
                className="rounded-md bg-primary px-4 py-2 text-sm font-medium text-surface hover:opacity-90 disabled:opacity-60"
              >
                {issuing ? 'Emitiendo…' : 'Confirmar emisión'}
              </button>
            </form>
          )}
        </section>
      )}

      <section aria-label="Filtros de credenciales" className="rounded-md border border-border bg-surface p-4">
        <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-[1fr_220px_auto] lg:items-end">
          <div>
            <label htmlFor="credentials-search" className="block text-xs font-medium text-primary">
              Buscar
            </label>
            <input
              id="credentials-search"
              type="search"
              placeholder="Número CRD, código o nombre de estudiante"
              value={search}
              onChange={(e) => {
                setSearch(e.target.value)
                setPage(1)
              }}
              className="mt-1 block w-full rounded-md border border-border bg-surface px-3 py-2 text-sm text-ink focus:border-accent focus:outline-none"
            />
          </div>

          <div>
            <label htmlFor="credentials-status" className="block text-xs font-medium text-primary">
              Estado efectivo
            </label>
            <select
              id="credentials-status"
              value={effectiveStatus}
              onChange={(e) => {
                setEffectiveStatus(e.target.value)
                setPage(1)
              }}
              className="mt-1 block w-full rounded-md border border-border bg-surface px-3 py-2 text-sm text-ink focus:border-accent focus:outline-none"
            >
              <option value="">Todos</option>
              <option value="Active">Vigente</option>
              <option value="Expired">Expirada</option>
              <option value="Suspended">Suspendida</option>
              <option value="Revoked">Revocada</option>
              <option value="Superseded">Reemplazada</option>
            </select>
          </div>

          <label className="inline-flex items-center gap-2 py-2 text-sm text-ink">
            <input
              type="checkbox"
              checked={currentOnly}
              onChange={(e) => {
                setCurrentOnly(e.target.checked)
                setPage(1)
              }}
            />
            Solo actuales
          </label>
        </div>
      </section>

      {loading && (
        <p role="status" className="text-sm text-muted">
          Cargando credenciales…
        </p>
      )}

      {error && (
        <div role="alert" className="rounded-md border border-danger/30 bg-danger/5 px-4 py-3 text-sm text-danger">
          {error}
        </div>
      )}

      {!loading && !error && data && data.items.length === 0 && (
        <div className="rounded-md border border-border bg-surface p-8 text-center">
          <p className="text-sm font-medium text-primary">No hay credenciales que coincidan</p>
          <p className="mt-1 text-xs text-muted">
            Emite una credencial nueva o ajusta los criterios de búsqueda.
          </p>
        </div>
      )}

      {!loading && !error && data && data.items.length > 0 && (
        <section className="rounded-md border border-border bg-surface">
          <div className="hidden overflow-x-auto md:block">
            <table className="w-full border-collapse text-left text-sm">
              <thead>
                <tr className="border-b border-border bg-background/60 text-xs font-semibold text-muted uppercase">
                  <th className="px-4 py-3">Credencial</th>
                  <th className="px-4 py-3">Estudiante</th>
                  <th className="px-4 py-3">Emisión / Vence</th>
                  <th className="px-4 py-3">Estado</th>
                  <th className="px-4 py-3 text-right">Acciones</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-border">
                {data.items.map((cred) => (
                  <tr key={cred.id} className="hover:bg-background/40">
                    <td className="px-4 py-3">
                      <p className="font-mono text-xs font-semibold text-primary">{cred.credentialNumber}</p>
                      {cred.replacedByCredentialNumber && (
                        <p className="mt-0.5 text-[11px] text-muted">
                          Reemplazada por {cred.replacedByCredentialNumber}
                        </p>
                      )}
                    </td>
                    <td className="px-4 py-3">
                      <Link
                        to={`/students/${cred.studentId}`}
                        className="font-medium text-primary hover:text-accent hover:underline"
                      >
                        {cred.studentFullName}
                      </Link>
                      <p className="font-mono text-xs text-muted">
                        {cred.studentCode} · {cred.programCode}
                      </p>
                    </td>
                    <td className="px-4 py-3 text-xs text-ink">
                      <p>Emitida: {cred.issuedAt.slice(0, 10)}</p>
                      <p className="text-muted">Vence: {cred.expiresAt.slice(0, 10)}</p>
                    </td>
                    <td className="px-4 py-3">
                      <div className="flex flex-wrap items-center gap-1.5">
                        <CredentialStatusBadge status={cred.effectiveStatus} />
                        {!cred.studentIsActive && (
                          <span className="rounded border border-danger/30 bg-danger/5 px-2 py-0.5 text-xs font-medium text-danger">
                            Estudiante inactivo
                          </span>
                        )}
                      </div>
                    </td>
                    <td className="px-4 py-3 text-right">
                      <div className="flex flex-wrap items-center justify-end gap-2">
                        <Link
                          to={`/credentials/${cred.id}/card`}
                          className="text-xs font-medium text-primary hover:text-accent hover:underline"
                        >
                          Tarjeta / PDF
                        </Link>
                        <CredentialActions
                          credential={cred}
                          onChanged={(msg) => {
                            setFeedbackSuccess(msg)
                            setRefreshTick((n) => n + 1)
                          }}
                          onError={(msg) => setFeedbackError(msg || null)}
                        />
                      </div>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>

          <ul className="divide-y divide-border md:hidden">
            {data.items.map((cred) => (
              <li key={cred.id} className="space-y-2 p-4">
                <div className="flex items-start justify-between gap-2">
                  <div className="min-w-0">
                    <p className="font-mono text-xs font-semibold text-primary">{cred.credentialNumber}</p>
                    <Link to={`/students/${cred.studentId}`} className="block truncate text-sm font-medium text-accent">
                      {cred.studentFullName}
                    </Link>
                    <p className="text-xs text-muted">
                      Vence: {cred.expiresAt.slice(0, 10)}
                    </p>
                  </div>
                  <CredentialStatusBadge status={cred.effectiveStatus} />
                </div>
                {cred.replacedByCredentialNumber && (
                  <p className="text-[11px] text-muted">
                    Reemplazada por {cred.replacedByCredentialNumber}
                  </p>
                )}
                <div className="flex flex-wrap items-center justify-between gap-2">
                  <Link
                    to={`/credentials/${cred.id}/card`}
                    className="text-xs font-medium text-primary hover:text-accent hover:underline"
                  >
                    Tarjeta / PDF
                  </Link>
                  <CredentialActions
                    credential={cred}
                    onChanged={(msg) => {
                      setFeedbackSuccess(msg)
                      setRefreshTick((n) => n + 1)
                    }}
                    onError={(msg) => setFeedbackError(msg || null)}
                  />
                </div>
              </li>
            ))}
          </ul>

          <div className="flex flex-wrap items-center justify-between gap-3 border-t border-border px-4 py-3 text-xs text-muted">
            <span>
              Mostrando {data.items.length} de {data.totalCount} credenciales
            </span>
            <div className="flex items-center gap-2">
              <button
                type="button"
                disabled={data.page <= 1}
                onClick={() => setPage((p) => Math.max(1, p - 1))}
                className="rounded border border-border bg-surface px-3 py-1.5 font-medium text-primary disabled:opacity-40"
              >
                Anterior
              </button>
              <span>
                Página {data.page} de {Math.max(1, data.totalPages)}
              </span>
              <button
                type="button"
                disabled={data.page >= data.totalPages}
                onClick={() => setPage((p) => p + 1)}
                className="rounded border border-border bg-surface px-3 py-1.5 font-medium text-primary disabled:opacity-40"
              >
                Siguiente
              </button>
            </div>
          </div>
        </section>
      )}
    </div>
  )
}
