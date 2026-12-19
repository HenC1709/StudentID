import { useEffect, useState } from 'react'
import { Link } from 'react-router'
import { useAuth } from '../../context/authContext'
import { ApiError, listPrograms, listStudents } from '../../services/api'
import type { AcademicProgram, PagedResponse, StudentListItem } from '../../types/students'
import { CredentialStatusBadge } from './CredentialStatusBadge'

const PAGE_SIZE = 10

export function StudentsListPage() {
  const { user } = useAuth()
  const [programs, setPrograms] = useState<AcademicProgram[]>([])
  const [search, setSearch] = useState('')
  const [programId, setProgramId] = useState('')
  const [credentialStatus, setCredentialStatus] = useState('')
  const [isActive, setIsActive] = useState<'' | 'true' | 'false'>('true')
  const [page, setPage] = useState(1)

  const [data, setData] = useState<PagedResponse<StudentListItem> | null>(null)
  const [loadedQueryKey, setLoadedQueryKey] = useState<string | null>(null)
  const [error, setError] = useState<string | null>(null)

  const queryKey = `${search}|${programId}|${credentialStatus}|${isActive}|${page}`
  const loading = loadedQueryKey !== queryKey

  useEffect(() => {
    const controller = new AbortController()
    listPrograms(false, controller.signal)
      .then((items) => {
        if (!controller.signal.aborted) {
          setPrograms(items)
        }
      })
      .catch(() => {
        // Non-blocking: main students fetch will surface connectivity/auth errors.
      })
    return () => controller.abort()
  }, [])

  useEffect(() => {
    const controller = new AbortController()

    listStudents(
      {
        search,
        programId: programId || undefined,
        credentialStatus: credentialStatus || undefined,
        isActive,
        page,
        pageSize: PAGE_SIZE,
      },
      controller.signal,
    )
      .then((result) => {
        if (!controller.signal.aborted) {
          setData(result)
          setError(null)
          setLoadedQueryKey(queryKey)
        }
      })
      .catch((err: unknown) => {
        if (!controller.signal.aborted) {
          setError(err instanceof ApiError ? err.message : 'No se pudo cargar la lista de estudiantes.')
          setLoadedQueryKey(queryKey)
        }
      })

    return () => controller.abort()
  }, [search, programId, credentialStatus, isActive, page, queryKey])

  function handleResetFilters() {
    setSearch('')
    setProgramId('')
    setCredentialStatus('')
    setIsActive('true')
    setPage(1)
  }

  const hasCustomFilters =
    search.trim() !== '' || programId !== '' || credentialStatus !== '' || isActive !== 'true'

  return (
    <div className="space-y-6">
      <header className="flex flex-wrap items-start justify-between gap-4">
        <div>
          <h1 className="text-2xl font-semibold tracking-tight text-primary">Estudiantes</h1>
          <p className="mt-1 text-sm text-muted">
            Registro institucional, búsqueda y gestión de expedientes estudiantiles.
          </p>
        </div>
        <div className="flex flex-wrap items-center gap-2">
          {user?.role === 'Admin' && (
            <Link
              to="/students/programs"
              className="rounded-md border border-border bg-surface px-3.5 py-2 text-sm font-medium text-primary hover:bg-background"
            >
              Programas académicos
            </Link>
          )}
          <Link
            to="/students/new"
            className="rounded-md bg-primary px-4 py-2 text-sm font-medium text-surface hover:opacity-90"
          >
            Nuevo estudiante
          </Link>
        </div>
      </header>

      <section
        aria-label="Filtros de estudiantes"
        className="rounded-md border border-border bg-surface p-4"
      >
        <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-4">
          <div>
            <label htmlFor="students-search" className="block text-xs font-medium text-primary">
              Buscar
            </label>
            <input
              id="students-search"
              type="search"
              placeholder="Código, nombre, documento o correo"
              value={search}
              onChange={(e) => {
                setSearch(e.target.value)
                setPage(1)
              }}
              className="mt-1 block w-full rounded-md border border-border bg-surface px-3 py-2 text-sm text-ink focus:border-accent focus:outline-none"
            />
          </div>

          <div>
            <label htmlFor="students-program" className="block text-xs font-medium text-primary">
              Programa académico
            </label>
            <select
              id="students-program"
              value={programId}
              onChange={(e) => {
                setProgramId(e.target.value)
                setPage(1)
              }}
              className="mt-1 block w-full rounded-md border border-border bg-surface px-3 py-2 text-sm text-ink focus:border-accent focus:outline-none"
            >
              <option value="">Todos los programas</option>
              {programs.map((program) => (
                <option key={program.id} value={program.id}>
                  {program.code} — {program.name}
                </option>
              ))}
            </select>
          </div>

          <div>
            <label htmlFor="students-cred-status" className="block text-xs font-medium text-primary">
              Estado de credencial
            </label>
            <select
              id="students-cred-status"
              value={credentialStatus}
              onChange={(e) => {
                setCredentialStatus(e.target.value)
                setPage(1)
              }}
              className="mt-1 block w-full rounded-md border border-border bg-surface px-3 py-2 text-sm text-ink focus:border-accent focus:outline-none"
            >
              <option value="">Todos</option>
              <option value="Active">Vigente</option>
              <option value="Expired">Expirada</option>
              <option value="Suspended">Suspendida</option>
              <option value="Revoked">Revocada</option>
              <option value="None">Sin credencial</option>
            </select>
          </div>

          <div>
            <label htmlFor="students-active" className="block text-xs font-medium text-primary">
              Estado del estudiante
            </label>
            <select
              id="students-active"
              value={isActive}
              onChange={(e) => {
                setIsActive(e.target.value as '' | 'true' | 'false')
                setPage(1)
              }}
              className="mt-1 block w-full rounded-md border border-border bg-surface px-3 py-2 text-sm text-ink focus:border-accent focus:outline-none"
            >
              <option value="true">Activos</option>
              <option value="false">Inactivos</option>
              <option value="">Todos</option>
            </select>
          </div>
        </div>

        {hasCustomFilters && (
          <div className="mt-3 flex justify-end">
            <button
              type="button"
              onClick={handleResetFilters}
              className="text-xs font-medium text-accent hover:underline"
            >
              Limpiar filtros
            </button>
          </div>
        )}
      </section>

      {loading && (
        <p role="status" className="text-sm text-muted">
          Cargando estudiantes…
        </p>
      )}

      {error && (
        <div role="alert" className="rounded-md border border-danger/30 bg-danger/5 px-4 py-3 text-sm text-danger">
          {error}
        </div>
      )}

      {!loading && !error && data && data.items.length === 0 && (
        <div className="rounded-md border border-border bg-surface p-8 text-center">
          <p className="text-sm font-medium text-primary">No se encontraron estudiantes</p>
          <p className="mt-1 text-xs text-muted">
            Ajusta los filtros o registra un nuevo estudiante en el sistema.
          </p>
        </div>
      )}

      {!loading && !error && data && data.items.length > 0 && (
        <section className="rounded-md border border-border bg-surface">
          <div className="hidden overflow-x-auto md:block">
            <table className="w-full border-collapse text-left text-sm">
              <thead>
                <tr className="border-b border-border bg-background/60 text-xs font-semibold text-muted uppercase">
                  <th className="px-4 py-3">Código</th>
                  <th className="px-4 py-3">Estudiante</th>
                  <th className="px-4 py-3">Documento</th>
                  <th className="px-4 py-3">Programa</th>
                  <th className="px-4 py-3">Credencial</th>
                  <th className="px-4 py-3 text-right">Acciones</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-border">
                {data.items.map((student) => (
                  <tr key={student.id} className="hover:bg-background/40">
                    <td className="px-4 py-3 font-mono text-xs font-medium text-primary">
                      {student.studentCode}
                    </td>
                    <td className="px-4 py-3">
                      <p className="font-medium text-primary">
                        {student.firstName} {student.lastName}
                      </p>
                      <p className="text-xs text-muted">{student.email}</p>
                    </td>
                    <td className="px-4 py-3 text-ink">{student.documentNumber}</td>
                    <td className="px-4 py-3">
                      <span className="text-ink">{student.programName}</span>
                      <span className="ml-1.5 font-mono text-xs text-muted">({student.programCode})</span>
                    </td>
                    <td className="px-4 py-3">
                      <div className="flex flex-wrap items-center gap-1.5">
                        <CredentialStatusBadge status={student.currentCredentialStatus} />
                        {!student.isActive && (
                          <span className="rounded border border-danger/30 bg-danger/5 px-2 py-0.5 text-xs font-medium text-danger">
                            Inactivo
                          </span>
                        )}
                      </div>
                    </td>
                    <td className="px-4 py-3 text-right whitespace-nowrap">
                      <Link
                        to={`/students/${student.id}`}
                        className="text-xs font-medium text-accent hover:underline"
                      >
                        Detalle
                      </Link>
                      <Link
                        to={`/students/${student.id}/edit`}
                        className="ml-3 text-xs font-medium text-primary hover:underline"
                      >
                        Editar
                      </Link>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>

          <ul className="divide-y divide-border md:hidden">
            {data.items.map((student) => (
              <li key={student.id} className="space-y-2 p-4">
                <div className="flex items-start justify-between gap-2">
                  <div className="min-w-0">
                    <p className="font-mono text-xs text-accent">{student.studentCode}</p>
                    <p className="truncate text-sm font-semibold text-primary">
                      {student.firstName} {student.lastName}
                    </p>
                    <p className="truncate text-xs text-muted">{student.programName}</p>
                  </div>
                  <CredentialStatusBadge status={student.currentCredentialStatus} />
                </div>
                <div className="flex flex-wrap items-center justify-between gap-2 text-xs text-muted">
                  <span>Doc: {student.documentNumber}</span>
                  <div className="flex gap-3">
                    <Link to={`/students/${student.id}`} className="font-medium text-accent hover:underline">
                      Detalle
                    </Link>
                    <Link to={`/students/${student.id}/edit`} className="font-medium text-primary hover:underline">
                      Editar
                    </Link>
                  </div>
                </div>
              </li>
            ))}
          </ul>

          <div className="flex flex-wrap items-center justify-between gap-3 border-t border-border px-4 py-3 text-xs text-muted">
            <span>
              Mostrando {data.items.length} de {data.totalCount} estudiantes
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
