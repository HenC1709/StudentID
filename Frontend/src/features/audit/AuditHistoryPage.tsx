import { useEffect, useState } from 'react'
import { useAuth } from '../../context/authContext'
import { ApiError, listAuditLogs } from '../../services/api'
import type { AuditLogItem } from '../../types/audit'
import type { PagedResponse } from '../../types/students'

const PAGE_SIZE = 20

const REGISTRAR_ENTITY_OPTIONS = [
  { value: '', label: 'Todas las permitidas' },
  { value: 'Student', label: 'Estudiantes (Student)' },
  { value: 'Credential', label: 'Credenciales (Credential)' },
]

const ADMIN_ENTITY_OPTIONS = [
  { value: '', label: 'Todas las entidades' },
  { value: 'Student', label: 'Estudiantes (Student)' },
  { value: 'Credential', label: 'Credenciales (Credential)' },
  { value: 'AcademicProgram', label: 'Programas (AcademicProgram)' },
  { value: 'User', label: 'Usuarios (User)' },
  { value: 'InstitutionSettings', label: 'Institución (InstitutionSettings)' },
]

const REGISTRAR_ACTION_OPTIONS = [
  { value: '', label: 'Todas las permitidas' },
  { value: 'StudentCreated', label: 'StudentCreated' },
  { value: 'StudentUpdated', label: 'StudentUpdated' },
  { value: 'StudentDeactivated', label: 'StudentDeactivated' },
  { value: 'CredentialIssued', label: 'CredentialIssued' },
  { value: 'CredentialRenewed', label: 'CredentialRenewed' },
  { value: 'CredentialSuspended', label: 'CredentialSuspended' },
  { value: 'CredentialReactivated', label: 'CredentialReactivated' },
  { value: 'CredentialRevoked', label: 'CredentialRevoked' },
]

const ADMIN_ACTION_OPTIONS = [
  ...REGISTRAR_ACTION_OPTIONS.slice(0, 1).map(() => ({ value: '', label: 'Todas las acciones' })),
  ...REGISTRAR_ACTION_OPTIONS.slice(1),
  { value: 'CredentialVerified', label: 'CredentialVerified' },
  { value: 'ProgramCreated', label: 'ProgramCreated' },
  { value: 'ProgramUpdated', label: 'ProgramUpdated' },
  { value: 'UserCreated', label: 'UserCreated' },
  { value: 'UserUpdated', label: 'UserUpdated' },
  { value: 'RoleAssigned', label: 'RoleAssigned' },
  { value: 'InstitutionSettingsUpdated', label: 'InstitutionSettingsUpdated' },
]

export function AuditHistoryPage() {
  const { user } = useAuth()
  const isAdmin = user?.role === 'Admin'

  const [entityType, setEntityType] = useState('')
  const [action, setAction] = useState('')
  const [actor, setActor] = useState('')
  const [from, setFrom] = useState('')
  const [to, setTo] = useState('')
  const [page, setPage] = useState(1)
  const [expandedId, setExpandedId] = useState<string | null>(null)

  const [data, setData] = useState<PagedResponse<AuditLogItem> | null>(null)
  const [loadedKey, setLoadedKey] = useState<string | null>(null)
  const [error, setError] = useState<string | null>(null)

  const queryKey = `${entityType}|${action}|${actor}|${from}|${to}|${page}`
  const loading = loadedKey !== queryKey

  useEffect(() => {
    const controller = new AbortController()

    listAuditLogs(
      {
        entityType: entityType || undefined,
        action: action || undefined,
        actor: actor || undefined,
        from: from || undefined,
        to: to || undefined,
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
          setError(err instanceof ApiError ? err.message : 'No se pudo cargar el historial de auditoría.')
          setLoadedKey(queryKey)
        }
      })

    return () => controller.abort()
  }, [entityType, action, actor, from, to, page, queryKey])

  const entityOptions = isAdmin ? ADMIN_ENTITY_OPTIONS : REGISTRAR_ENTITY_OPTIONS
  const actionOptions = isAdmin ? ADMIN_ACTION_OPTIONS : REGISTRAR_ACTION_OPTIONS
  const hasFilters = Boolean(entityType || action || actor.trim() || from || to)

  function handleClear() {
    setEntityType('')
    setAction('')
    setActor('')
    setFrom('')
    setTo('')
    setPage(1)
  }

  return (
    <div className="space-y-6">
      <header>
        <h1 className="text-2xl font-semibold tracking-tight text-primary">Historial de auditoría</h1>
        <p className="mt-1 text-sm text-muted">
          Registro inmutable de operaciones en UTC.
          {!isAdmin && ' Tu rol muestra únicamente historial operativo de estudiantes y credenciales.'}
        </p>
      </header>

      <section aria-label="Filtros de auditoría" className="rounded-md border border-border bg-surface p-4">
        <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-5">
          <div>
            <label htmlFor="audit-entity" className="block text-xs font-medium text-primary">
              Entidad
            </label>
            <select
              id="audit-entity"
              value={entityType}
              onChange={(e) => {
                setEntityType(e.target.value)
                setPage(1)
              }}
              className="mt-1 block w-full rounded-md border border-border bg-surface px-3 py-2 text-sm text-ink focus:border-accent focus:outline-none"
            >
              {entityOptions.map((opt) => (
                <option key={opt.value} value={opt.value}>
                  {opt.label}
                </option>
              ))}
            </select>
          </div>

          <div>
            <label htmlFor="audit-action" className="block text-xs font-medium text-primary">
              Acción
            </label>
            <select
              id="audit-action"
              value={action}
              onChange={(e) => {
                setAction(e.target.value)
                setPage(1)
              }}
              className="mt-1 block w-full rounded-md border border-border bg-surface px-3 py-2 text-sm text-ink focus:border-accent focus:outline-none"
            >
              {actionOptions.map((opt) => (
                <option key={opt.value} value={opt.value}>
                  {opt.label}
                </option>
              ))}
            </select>
          </div>

          <div>
            <label htmlFor="audit-actor" className="block text-xs font-medium text-primary">
              Usuario actor
            </label>
            <input
              id="audit-actor"
              type="search"
              placeholder="Correo o nombre"
              value={actor}
              onChange={(e) => {
                setActor(e.target.value)
                setPage(1)
              }}
              className="mt-1 block w-full rounded-md border border-border bg-surface px-3 py-2 text-sm text-ink focus:border-accent focus:outline-none"
            />
          </div>

          <div>
            <label htmlFor="audit-from" className="block text-xs font-medium text-primary">
              Desde (UTC)
            </label>
            <input
              id="audit-from"
              type="date"
              value={from}
              onChange={(e) => {
                setFrom(e.target.value)
                setPage(1)
              }}
              className="mt-1 block w-full rounded-md border border-border bg-surface px-3 py-2 text-sm text-ink focus:border-accent focus:outline-none"
            />
          </div>

          <div>
            <label htmlFor="audit-to" className="block text-xs font-medium text-primary">
              Hasta (UTC)
            </label>
            <input
              id="audit-to"
              type="date"
              value={to}
              onChange={(e) => {
                setTo(e.target.value)
                setPage(1)
              }}
              className="mt-1 block w-full rounded-md border border-border bg-surface px-3 py-2 text-sm text-ink focus:border-accent focus:outline-none"
            />
          </div>
        </div>

        {hasFilters && (
          <div className="mt-3 flex justify-end">
            <button
              type="button"
              onClick={handleClear}
              className="text-xs font-medium text-accent hover:underline"
            >
              Limpiar filtros
            </button>
          </div>
        )}
      </section>

      {loading && (
        <p role="status" className="text-sm text-muted">
          Cargando registros de auditoría…
        </p>
      )}

      {error && (
        <div role="alert" className="rounded-md border border-danger/30 bg-danger/5 px-4 py-3 text-sm text-danger">
          {error}
        </div>
      )}

      {!loading && !error && data && data.items.length === 0 && (
        <div className="rounded-md border border-border bg-surface p-8 text-center">
          <p className="text-sm font-medium text-primary">No hay registros de auditoría</p>
          <p className="mt-1 text-xs text-muted">Ajusta los filtros o realiza operaciones en el sistema.</p>
        </div>
      )}

      {!loading && !error && data && data.items.length > 0 && (
        <section className="rounded-md border border-border bg-surface">
          <div className="hidden overflow-x-auto md:block">
            <table className="w-full border-collapse text-left text-sm">
              <thead>
                <tr className="border-b border-border bg-background/60 text-xs font-semibold text-muted uppercase">
                  <th className="px-4 py-3">Fecha (UTC)</th>
                  <th className="px-4 py-3">Acción</th>
                  <th className="px-4 py-3">Entidad</th>
                  <th className="px-4 py-3">Actor</th>
                  <th className="px-4 py-3 text-right">Detalle</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-border">
                {data.items.map((item) => {
                  const hasPayload = Boolean(item.previousValues || item.newValues)
                  const isExpanded = expandedId === item.id
                  return (
                    <tr key={item.id} className="align-top hover:bg-background/40">
                      <td className="px-4 py-3 font-mono text-xs whitespace-nowrap text-muted">
                        {item.timestamp.slice(0, 19).replace('T', ' ')}
                      </td>
                      <td className="px-4 py-3">
                        <span className="inline-flex rounded border border-border bg-background px-2 py-0.5 font-mono text-xs font-medium text-primary">
                          {item.action}
                        </span>
                      </td>
                      <td className="px-4 py-3 text-xs text-ink">{item.entityType}</td>
                      <td className="px-4 py-3 text-xs">
                        <p className="font-medium text-primary">{item.actorFullName ?? 'Sistema'}</p>
                        {item.actorEmail && <p className="text-muted">{item.actorEmail}</p>}
                      </td>
                      <td className="px-4 py-3 text-right">
                        {hasPayload ? (
                          <div className="space-y-2 text-left">
                            <div className="text-right">
                              <button
                                type="button"
                                onClick={() => setExpandedId(isExpanded ? null : item.id)}
                                className="text-xs font-medium text-accent hover:underline"
                              >
                                {isExpanded ? 'Ocultar' : 'Ver valores'}
                              </button>
                            </div>
                            {isExpanded && (
                              <div className="space-y-1.5 rounded border border-border bg-background p-2.5 font-mono text-[11px] break-all text-ink">
                                {item.previousValues && (
                                  <p>
                                    <span className="font-semibold text-muted">Antes: </span>
                                    {item.previousValues}
                                  </p>
                                )}
                                {item.newValues && (
                                  <p>
                                    <span className="font-semibold text-muted">Después: </span>
                                    {item.newValues}
                                  </p>
                                )}
                              </div>
                            )}
                          </div>
                        ) : (
                          <span className="text-xs text-muted">—</span>
                        )}
                      </td>
                    </tr>
                  )
                })}
              </tbody>
            </table>
          </div>

          <ul className="divide-y divide-border md:hidden">
            {data.items.map((item) => (
              <li key={item.id} className="space-y-1.5 p-4 text-xs">
                <div className="flex flex-wrap items-center justify-between gap-2">
                  <span className="rounded border border-border bg-background px-2 py-0.5 font-mono font-medium text-primary">
                    {item.action}
                  </span>
                  <span className="font-mono text-muted">
                    {item.timestamp.slice(0, 16).replace('T', ' ')} UTC
                  </span>
                </div>
                <p className="text-ink">
                  {item.entityType} · {item.actorFullName ?? item.actorEmail ?? 'Sistema'}
                </p>
                {item.newValues && (
                  <p className="rounded border border-border bg-background p-2 font-mono text-[11px] break-all text-muted">
                    {item.newValues}
                  </p>
                )}
              </li>
            ))}
          </ul>

          <div className="flex flex-wrap items-center justify-between gap-3 border-t border-border px-4 py-3 text-xs text-muted">
            <span>
              Mostrando {data.items.length} de {data.totalCount} registros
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
