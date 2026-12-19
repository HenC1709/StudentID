import { useEffect, useState, type FormEvent } from 'react'
import { Link, useNavigate, useParams } from 'react-router'
import { useAuth } from '../../context/authContext'
import {
  ApiError,
  createStudent,
  getStudent,
  listPrograms,
  updateStudent,
  uploadStudentPhoto,
} from '../../services/api'
import type { AcademicProgram } from '../../types/students'

const MAX_PHOTO_BYTES = 2 * 1024 * 1024
const ALLOWED_MIME_TYPES = new Set(['image/jpeg', 'image/png', 'image/webp'])

interface FieldErrors {
  firstName?: string
  lastName?: string
  documentNumber?: string
  email?: string
  programId?: string
  enrollmentDate?: string
  photo?: string
}

function toDateInputValue(iso?: string): string {
  if (!iso) {
    return new Date().toISOString().slice(0, 10)
  }
  return iso.slice(0, 10)
}

export function StudentFormPage() {
  const { id } = useParams()
  const isEditing = Boolean(id)
  const navigate = useNavigate()
  const { user } = useAuth()

  const [programs, setPrograms] = useState<AcademicProgram[]>([])
  const [loadedKey, setLoadedKey] = useState<string | null>(null)
  const [loadError, setLoadError] = useState<string | null>(null)

  const [firstName, setFirstName] = useState('')
  const [lastName, setLastName] = useState('')
  const [documentNumber, setDocumentNumber] = useState('')
  const [email, setEmail] = useState('')
  const [phone, setPhone] = useState('')
  const [programId, setProgramId] = useState('')
  const [enrollmentDate, setEnrollmentDate] = useState(toDateInputValue())
  const [photoFile, setPhotoFile] = useState<File | null>(null)

  const [errors, setErrors] = useState<FieldErrors>({})
  const [submitError, setSubmitError] = useState<string | null>(null)
  const [submitting, setSubmitting] = useState(false)

  const formKey = isEditing ? `edit:${id}` : 'create'
  const loading = loadedKey !== formKey

  useEffect(() => {
    const controller = new AbortController()

    const loadData = async () => {
      const programList = await listPrograms(!isEditing, controller.signal)
      if (controller.signal.aborted) return
      setPrograms(programList)

      if (isEditing && id) {
        const student = await getStudent(id, controller.signal)
        if (controller.signal.aborted) return
        setFirstName(student.firstName)
        setLastName(student.lastName)
        setDocumentNumber(student.documentNumber)
        setEmail(student.email)
        setPhone(student.phone ?? '')
        setProgramId(student.programId)
        setEnrollmentDate(toDateInputValue(student.enrollmentDate))
      } else if (programList.length > 0) {
        setProgramId(programList[0].id)
      }
    }

    loadData()
      .then(() => {
        if (!controller.signal.aborted) {
          setLoadError(null)
          setLoadedKey(formKey)
        }
      })
      .catch((err: unknown) => {
        if (!controller.signal.aborted) {
          setLoadError(err instanceof ApiError ? err.message : 'No se pudieron cargar los datos del formulario.')
          setLoadedKey(formKey)
        }
      })

    return () => controller.abort()
  }, [formKey, id, isEditing])

  function validate(): FieldErrors {
    const next: FieldErrors = {}
    if (!firstName.trim()) next.firstName = 'El nombre es obligatorio.'
    if (!lastName.trim()) next.lastName = 'El apellido es obligatorio.'
    if (!documentNumber.trim()) next.documentNumber = 'El número de documento es obligatorio.'
    if (!email.trim() || !/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(email.trim())) {
      next.email = 'Ingresa un correo electrónico válido.'
    }
    if (!programId) next.programId = 'Selecciona un programa académico.'
    if (!enrollmentDate) next.enrollmentDate = 'La fecha de matrícula es obligatoria.'

    if (photoFile) {
      if (!ALLOWED_MIME_TYPES.has(photoFile.type)) {
        next.photo = 'Formato no permitido. Usa JPEG, PNG o WebP.'
      } else if (photoFile.size > MAX_PHOTO_BYTES) {
        next.photo = 'La fotografía supera el límite máximo de 2 MB.'
      }
    }

    return next
  }

  async function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const validationErrors = validate()
    setErrors(validationErrors)
    if (Object.keys(validationErrors).length > 0) {
      return
    }

    setSubmitError(null)
    setSubmitting(true)

    const payload = {
      firstName: firstName.trim(),
      lastName: lastName.trim(),
      documentNumber: documentNumber.trim(),
      email: email.trim(),
      phone: phone.trim() ? phone.trim() : null,
      programId,
      enrollmentDate: `${enrollmentDate}T00:00:00.000Z`,
    }

    try {
      const saved = isEditing && id
        ? await updateStudent(id, payload)
        : await createStudent(payload)

      if (photoFile) {
        await uploadStudentPhoto(saved.id, photoFile)
      }

      navigate(`/students/${saved.id}`, { replace: true })
    } catch (err) {
      if (err instanceof ApiError) {
        setSubmitError(err.message)
      } else {
        setSubmitError('No se pudo guardar el expediente del estudiante.')
      }
    } finally {
      setSubmitting(false)
    }
  }

  return (
    <div className="max-w-2xl space-y-6">
      <header className="flex flex-wrap items-center justify-between gap-3">
        <div>
          <h1 className="text-2xl font-semibold tracking-tight text-primary">
            {isEditing ? 'Editar estudiante' : 'Registrar estudiante'}
          </h1>
          <p className="mt-1 text-sm text-muted">
            {isEditing
              ? 'Actualiza los datos del expediente; el código estudiantil se mantiene inmutable.'
              : 'El código estudiantil (STU-YYYY-NNNN) se genera automáticamente al guardar.'}
          </p>
        </div>
        <Link
          to={isEditing && id ? `/students/${id}` : '/students'}
          className="rounded-md border border-border bg-surface px-3.5 py-2 text-sm font-medium text-primary hover:bg-background"
        >
          Cancelar
        </Link>
      </header>

      {loading && (
        <p role="status" className="text-sm text-muted">
          Cargando formulario…
        </p>
      )}

      {loadError && (
        <div role="alert" className="rounded-md border border-danger/30 bg-danger/5 px-4 py-3 text-sm text-danger">
          {loadError}
        </div>
      )}

      {!loading && !loadError && programs.length === 0 && (
        <div className="rounded-md border border-warning/40 bg-warning/10 p-4 text-sm text-primary">
          No hay programas académicos activos disponibles.{' '}
          {user?.role === 'Admin' ? (
            <Link to="/students/programs" className="font-medium text-accent underline">
              Crear un programa académico
            </Link>
          ) : (
            'Solicita a un administrador crear al menos un programa académico.'
          )}
        </div>
      )}

      {!loading && !loadError && (
        <form onSubmit={handleSubmit} noValidate className="space-y-5 rounded-md border border-border bg-surface p-6">
          {submitError && (
            <div role="alert" className="rounded-md border border-danger/30 bg-danger/5 px-4 py-3 text-sm text-danger">
              {submitError}
            </div>
          )}

          <div className="grid gap-4 sm:grid-cols-2">
            <div>
              <label htmlFor="student-firstName" className="block text-sm font-medium text-primary">
                Nombre
              </label>
              <input
                id="student-firstName"
                value={firstName}
                onChange={(e) => setFirstName(e.target.value)}
                disabled={submitting}
                aria-invalid={errors.firstName ? 'true' : 'false'}
                className="mt-1 block w-full rounded-md border border-border px-3 py-2 text-sm text-ink focus:border-accent focus:outline-none"
              />
              {errors.firstName && <p className="mt-1 text-xs text-danger">{errors.firstName}</p>}
            </div>

            <div>
              <label htmlFor="student-lastName" className="block text-sm font-medium text-primary">
                Apellido
              </label>
              <input
                id="student-lastName"
                value={lastName}
                onChange={(e) => setLastName(e.target.value)}
                disabled={submitting}
                aria-invalid={errors.lastName ? 'true' : 'false'}
                className="mt-1 block w-full rounded-md border border-border px-3 py-2 text-sm text-ink focus:border-accent focus:outline-none"
              />
              {errors.lastName && <p className="mt-1 text-xs text-danger">{errors.lastName}</p>}
            </div>
          </div>

          <div className="grid gap-4 sm:grid-cols-2">
            <div>
              <label htmlFor="student-document" className="block text-sm font-medium text-primary">
                Número de documento
              </label>
              <input
                id="student-document"
                value={documentNumber}
                onChange={(e) => setDocumentNumber(e.target.value)}
                disabled={submitting}
                aria-invalid={errors.documentNumber ? 'true' : 'false'}
                className="mt-1 block w-full rounded-md border border-border px-3 py-2 text-sm text-ink focus:border-accent focus:outline-none"
              />
              {errors.documentNumber && <p className="mt-1 text-xs text-danger">{errors.documentNumber}</p>}
            </div>

            <div>
              <label htmlFor="student-email" className="block text-sm font-medium text-primary">
                Correo electrónico
              </label>
              <input
                id="student-email"
                type="email"
                value={email}
                onChange={(e) => setEmail(e.target.value)}
                disabled={submitting}
                aria-invalid={errors.email ? 'true' : 'false'}
                className="mt-1 block w-full rounded-md border border-border px-3 py-2 text-sm text-ink focus:border-accent focus:outline-none"
              />
              {errors.email && <p className="mt-1 text-xs text-danger">{errors.email}</p>}
            </div>
          </div>

          <div className="grid gap-4 sm:grid-cols-2">
            <div>
              <label htmlFor="student-phone" className="block text-sm font-medium text-primary">
                Teléfono <span className="font-normal text-muted">(opcional)</span>
              </label>
              <input
                id="student-phone"
                value={phone}
                onChange={(e) => setPhone(e.target.value)}
                disabled={submitting}
                className="mt-1 block w-full rounded-md border border-border px-3 py-2 text-sm text-ink focus:border-accent focus:outline-none"
              />
            </div>

            <div>
              <label htmlFor="student-enrollmentDate" className="block text-sm font-medium text-primary">
                Fecha de matrícula
              </label>
              <input
                id="student-enrollmentDate"
                type="date"
                value={enrollmentDate}
                onChange={(e) => setEnrollmentDate(e.target.value)}
                disabled={submitting}
                aria-invalid={errors.enrollmentDate ? 'true' : 'false'}
                className="mt-1 block w-full rounded-md border border-border px-3 py-2 text-sm text-ink focus:border-accent focus:outline-none"
              />
              {errors.enrollmentDate && <p className="mt-1 text-xs text-danger">{errors.enrollmentDate}</p>}
            </div>
          </div>

          <div>
            <label htmlFor="student-program" className="block text-sm font-medium text-primary">
              Programa académico
            </label>
            <select
              id="student-program"
              value={programId}
              onChange={(e) => setProgramId(e.target.value)}
              disabled={submitting || programs.length === 0}
              aria-invalid={errors.programId ? 'true' : 'false'}
              className="mt-1 block w-full rounded-md border border-border bg-surface px-3 py-2 text-sm text-ink focus:border-accent focus:outline-none"
            >
              <option value="">Selecciona un programa</option>
              {programs.map((program) => (
                <option key={program.id} value={program.id}>
                  {program.code} — {program.name}
                  {!program.isActive ? ' (Inactivo)' : ''}
                </option>
              ))}
            </select>
            {errors.programId && <p className="mt-1 text-xs text-danger">{errors.programId}</p>}
          </div>

          <div>
            <label htmlFor="student-photo" className="block text-sm font-medium text-primary">
              Fotografía <span className="font-normal text-muted">(opcional — JPEG, PNG o WebP, máx. 2 MB)</span>
            </label>
            <input
              id="student-photo"
              type="file"
              accept="image/jpeg,image/png,image/webp"
              onChange={(e) => setPhotoFile(e.target.files?.[0] ?? null)}
              disabled={submitting}
              className="mt-1 block w-full text-sm text-muted file:mr-3 file:rounded-md file:border file:border-border file:bg-background file:px-3 file:py-1.5 file:text-xs file:font-medium file:text-primary"
            />
            {errors.photo && <p className="mt-1 text-xs text-danger">{errors.photo}</p>}
          </div>

          <div className="flex justify-end gap-3 border-t border-border pt-4">
            <Link
              to={isEditing && id ? `/students/${id}` : '/students'}
              className="rounded-md border border-border px-4 py-2 text-sm font-medium text-ink hover:bg-background"
            >
              Cancelar
            </Link>
            <button
              type="submit"
              disabled={submitting || programs.length === 0}
              className="rounded-md bg-primary px-4 py-2 text-sm font-medium text-surface hover:opacity-90 disabled:cursor-not-allowed disabled:opacity-60"
            >
              {submitting ? 'Guardando…' : isEditing ? 'Guardar cambios' : 'Registrar estudiante'}
            </button>
          </div>
        </form>
      )}
    </div>
  )
}
