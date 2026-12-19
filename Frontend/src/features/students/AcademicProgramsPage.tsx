import { useEffect, useState, type FormEvent } from 'react'
import { Link } from 'react-router'
import { ApiError, createProgram, listPrograms, updateProgram } from '../../services/api'
import type { AcademicProgram } from '../../types/students'

export function AcademicProgramsPage() {
  const [programs, setPrograms] = useState<AcademicProgram[]>([])
  const [loading, setLoading] = useState(true)
  const [loadError, setLoadError] = useState<string | null>(null)

  const [code, setCode] = useState('')
  const [name, setName] = useState('')
  const [formError, setFormError] = useState<string | null>(null)
  const [formSuccess, setFormSuccess] = useState<string | null>(null)
  const [submitting, setSubmitting] = useState(false)

  const [editingId, setEditingId] = useState<string | null>(null)
  const [editCode, setEditCode] = useState('')
  const [editName, setEditName] = useState('')
  const [editActive, setEditActive] = useState(true)

  useEffect(() => {
    const controller = new AbortController()
    listPrograms(false, controller.signal)
      .then((data) => {
        if (!controller.signal.aborted) {
          setPrograms(data)
        }
      })
      .catch((error: unknown) => {
        if (!controller.signal.aborted) {
          setLoadError(error instanceof ApiError ? error.message : 'No se pudieron cargar los programas.')
        }
      })
      .finally(() => {
        if (!controller.signal.aborted) {
          setLoading(false)
        }
      })
    return () => controller.abort()
  }, [])

  async function handleCreate(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    setFormError(null)
    setFormSuccess(null)

    const trimmedCode = code.trim()
    const trimmedName = name.trim()
    if (!trimmedCode || !trimmedName) {
      setFormError('Ingresa código y nombre del programa académico.')
      return
    }

    setSubmitting(true)
    try {
      const created = await createProgram({ code: trimmedCode, name: trimmedName })
      setPrograms((prev) => [...prev, created].sort((a, b) => a.name.localeCompare(b.name)))
      setCode('')
      setName('')
      setFormSuccess(`Programa ${created.code} creado correctamente.`)
    } catch (error) {
      setFormError(error instanceof ApiError ? error.message : 'No se pudo crear el programa.')
    } finally {
      setSubmitting(false)
    }
  }

  function startEdit(program: AcademicProgram) {
    setEditingId(program.id)
    setEditCode(program.code)
    setEditName(program.name)
    setEditActive(program.isActive)
    setFormError(null)
    setFormSuccess(null)
  }

  async function handleSaveEdit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (!editingId) return
    setFormError(null)
    setFormSuccess(null)

    if (!editCode.trim() || !editName.trim()) {
      setFormError('Código y nombre son obligatorios.')
      return
    }

    setSubmitting(true)
    try {
      const updated = await updateProgram(editingId, {
        code: editCode.trim(),
        name: editName.trim(),
        isActive: editActive,
      })
      setPrograms((prev) =>
        prev
          .map((p) => (p.id === updated.id ? updated : p))
          .sort((a, b) => a.name.localeCompare(b.name)),
      )
      setEditingId(null)
      setFormSuccess(`Programa ${updated.code} actualizado.`)
    } catch (error) {
      setFormError(error instanceof ApiError ? error.message : 'No se pudo actualizar el programa.')
    } finally {
      setSubmitting(false)
    }
  }

  return (
    <div className="space-y-6">
      <header className="flex flex-wrap items-center justify-between gap-3">
        <div>
          <h1 className="text-2xl font-semibold tracking-tight text-primary">Programas académicos</h1>
          <p className="mt-1 text-sm text-muted">
            Catálogo administrado de carreras y programas disponibles para matrícula.
          </p>
        </div>
        <Link
          to="/students"
          className="rounded-md border border-border bg-surface px-3.5 py-2 text-sm font-medium text-primary hover:bg-background"
        >
          Volver a estudiantes
        </Link>
      </header>

      {formError && (
        <div role="alert" className="rounded-md border border-danger/30 bg-danger/5 px-4 py-3 text-sm text-danger">
          {formError}
        </div>
      )}
      {formSuccess && (
        <div role="status" className="rounded-md border border-success/30 bg-success/10 px-4 py-3 text-sm text-success">
          {formSuccess}
        </div>
      )}

      <section className="rounded-md border border-border bg-surface p-5">
        <h2 className="text-sm font-semibold text-primary">Nuevo programa</h2>
        <form onSubmit={handleCreate} noValidate className="mt-4 grid gap-4 sm:grid-cols-[160px_1fr_auto] sm:items-end">
          <div>
            <label htmlFor="program-code" className="block text-xs font-medium text-primary">
              Código
            </label>
            <input
              id="program-code"
              type="text"
              maxLength={32}
              placeholder="CS-101"
              value={code}
              onChange={(e) => setCode(e.target.value)}
              disabled={submitting}
              className="mt-1 block w-full rounded-md border border-border bg-surface px-3 py-2 text-sm text-ink focus:border-accent focus:outline-none"
            />
          </div>
          <div>
            <label htmlFor="program-name" className="block text-xs font-medium text-primary">
              Nombre del programa
            </label>
            <input
              id="program-name"
              type="text"
              maxLength={150}
              placeholder="Ingeniería en Sistemas"
              value={name}
              onChange={(e) => setName(e.target.value)}
              disabled={submitting}
              className="mt-1 block w-full rounded-md border border-border bg-surface px-3 py-2 text-sm text-ink focus:border-accent focus:outline-none"
            />
          </div>
          <button
            type="submit"
            disabled={submitting}
            className="rounded-md bg-primary px-4 py-2 text-sm font-medium text-surface hover:opacity-90 disabled:opacity-60"
          >
            {submitting ? 'Guardando…' : 'Agregar'}
          </button>
        </form>
      </section>

      {loading && (
        <p role="status" className="text-sm text-muted">
          Cargando programas…
        </p>
      )}
      {loadError && (
        <div role="alert" className="rounded-md border border-danger/30 bg-danger/5 px-4 py-3 text-sm text-danger">
          {loadError}
        </div>
      )}

      {!loading && !loadError && programs.length === 0 && (
        <div className="rounded-md border border-border bg-surface p-6 text-sm text-muted">
          Aún no hay programas académicos registrados. Crea el primero arriba para poder matricular estudiantes.
        </div>
      )}

      {!loading && !loadError && programs.length > 0 && (
        <section className="rounded-md border border-border bg-surface">
          <ul className="divide-y divide-border">
            {programs.map((program) => (
              <li key={program.id} className="px-5 py-3.5">
                {editingId === program.id ? (
                  <form onSubmit={handleSaveEdit} className="grid gap-3 sm:grid-cols-[140px_1fr_auto_auto] sm:items-center">
                    <input
                      aria-label="Código"
                      value={editCode}
                      onChange={(e) => setEditCode(e.target.value)}
                      className="rounded-md border border-border px-2.5 py-1.5 text-sm text-ink focus:border-accent focus:outline-none"
                    />
                    <input
                      aria-label="Nombre"
                      value={editName}
                      onChange={(e) => setEditName(e.target.value)}
                      className="rounded-md border border-border px-2.5 py-1.5 text-sm text-ink focus:border-accent focus:outline-none"
                    />
                    <label className="inline-flex items-center gap-2 text-xs text-ink">
                      <input
                        type="checkbox"
                        checked={editActive}
                        onChange={(e) => setEditActive(e.target.checked)}
                      />
                      Activo
                    </label>
                    <div className="flex gap-2">
                      <button
                        type="submit"
                        disabled={submitting}
                        className="rounded-md bg-primary px-3 py-1.5 text-xs font-medium text-surface"
                      >
                        Guardar
                      </button>
                      <button
                        type="button"
                        onClick={() => setEditingId(null)}
                        className="rounded-md border border-border px-3 py-1.5 text-xs font-medium text-ink"
                      >
                        Cancelar
                      </button>
                    </div>
                  </form>
                ) : (
                  <div className="flex flex-wrap items-center justify-between gap-3">
                    <div className="min-w-0">
                      <p className="text-sm font-medium text-primary">
                        <span className="font-mono text-xs text-accent">{program.code}</span>{' '}
                        {program.name}
                      </p>
                    </div>
                    <div className="flex items-center gap-3">
                      <span
                        className={`rounded border px-2 py-0.5 text-xs font-medium ${
                          program.isActive
                            ? 'border-success/30 bg-success/10 text-success'
                            : 'border-border bg-background text-muted'
                        }`}
                      >
                        {program.isActive ? 'Activo' : 'Inactivo'}
                      </span>
                      <button
                        type="button"
                        onClick={() => startEdit(program)}
                        className="text-xs font-medium text-accent hover:underline"
                      >
                        Editar
                      </button>
                    </div>
                  </div>
                )}
              </li>
            ))}
          </ul>
        </section>
      )}
    </div>
  )
}
