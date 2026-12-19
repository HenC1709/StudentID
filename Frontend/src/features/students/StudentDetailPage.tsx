import { useEffect, useState, type ChangeEvent } from 'react'
import { Link, useParams } from 'react-router'
import {
  ApiError,
  deactivateStudent,
  getStudent,
  issueCredential,
  listStudentCredentials,
  uploadStudentPhoto,
} from '../../services/api'
import type { CredentialRecord } from '../../types/credentials'
import type { StudentDetail } from '../../types/students'
import { CredentialActions } from '../credentials/CredentialActions'
import { CredentialStatusBadge } from './CredentialStatusBadge'

const MAX_PHOTO_BYTES = 2 * 1024 * 1024
const ALLOWED_MIME_TYPES = new Set(['image/jpeg', 'image/png', 'image/webp'])

export function StudentDetailPage() {
  const { id } = useParams()
  const [student, setStudent] = useState<StudentDetail | null>(null)
  const [credentials, setCredentials] = useState<CredentialRecord[]>([])
  const [refreshTick, setRefreshTick] = useState(0)
  const [loadedKey, setLoadedKey] = useState<string | null>(null)
  const [error, setError] = useState<string | null>(null)

  const [photoVersion, setPhotoVersion] = useState(0)
  const [uploadingPhoto, setUploadingPhoto] = useState(false)
  const [issuingCredential, setIssuingCredential] = useState(false)
  const [actionError, setActionError] = useState<string | null>(null)
  const [actionSuccess, setActionSuccess] = useState<string | null>(null)

  const [confirmDeactivate, setConfirmDeactivate] = useState(false)
  const [deactivating, setDeactivating] = useState(false)
  const [qrVisibleId, setQrVisibleId] = useState<string | null>(null)

  const requestKey = id ? `${id}|${refreshTick}` : null
  const loading = Boolean(requestKey) && loadedKey !== requestKey

  useEffect(() => {
    if (!id || !requestKey) return
    const controller = new AbortController()

    Promise.all([getStudent(id, controller.signal), listStudentCredentials(id, controller.signal)])
      .then(([studentData, credentialList]) => {
        if (!controller.signal.aborted) {
          setStudent(studentData)
          setCredentials(credentialList)
          setError(null)
          setLoadedKey(requestKey)
        }
      })
      .catch((err: unknown) => {
        if (!controller.signal.aborted) {
          setError(err instanceof ApiError ? err.message : 'No se pudo cargar el estudiante.')
          setLoadedKey(requestKey)
        }
      })

    return () => controller.abort()
  }, [id, requestKey])

  async function handlePhotoChange(event: ChangeEvent<HTMLInputElement>) {
    const file = event.target.files?.[0]
    event.target.value = ''
    if (!file || !student) return

    setActionError(null)
    setActionSuccess(null)

    if (!ALLOWED_MIME_TYPES.has(file.type)) {
      setActionError('Formato no permitido. Solo se aceptan imágenes JPEG, PNG o WebP.')
      return
    }
    if (file.size > MAX_PHOTO_BYTES) {
      setActionError('La fotografía supera el tamaño máximo permitido de 2 MB.')
      return
    }

    setUploadingPhoto(true)
    try {
      const updated = await uploadStudentPhoto(student.id, file)
      setStudent(updated)
      setPhotoVersion((v) => v + 1)
      setActionSuccess('Fotografía actualizada correctamente.')
    } catch (err) {
      setActionError(err instanceof ApiError ? err.message : 'No se pudo subir la fotografía.')
    } finally {
      setUploadingPhoto(false)
    }
  }

  async function handleIssueForStudent() {
    if (!student) return
    setActionError(null)
    setActionSuccess(null)
    setIssuingCredential(true)
    try {
      const created = await issueCredential({ studentId: student.id })
      setActionSuccess(`Credencial ${created.credentialNumber} emitida correctamente.`)
      setRefreshTick((n) => n + 1)
    } catch (err) {
      setActionError(err instanceof ApiError ? err.message : 'No se pudo emitir la credencial.')
    } finally {
      setIssuingCredential(false)
    }
  }

  async function handleDeactivate() {
    if (!student) return
    setActionError(null)
    setActionSuccess(null)
    setDeactivating(true)

    try {
      const updated = await deactivateStudent(student.id)
      setStudent(updated)
      setConfirmDeactivate(false)
      setActionSuccess('Estudiante desactivado. No se podrán emitir nuevas credenciales y las verificaciones futuras serán inválidas.')
    } catch (err) {
      setActionError(err instanceof ApiError ? err.message : 'No se pudo desactivar el estudiante.')
    } finally {
      setDeactivating(false)
    }
  }

  if (loading) {
    return (
      <p role="status" className="text-sm text-muted">
        Cargando expediente…
      </p>
    )
  }

  if (error || !student) {
    return (
      <div className="space-y-4">
        <div role="alert" className="rounded-md border border-danger/30 bg-danger/5 px-4 py-3 text-sm text-danger">
          {error ?? 'Estudiante no encontrado.'}
        </div>
        <Link to="/students" className="text-sm font-medium text-accent hover:underline">
          Volver a estudiantes
        </Link>
      </div>
    )
  }

  const initials = `${student.firstName.charAt(0)}${student.lastName.charAt(0)}`.toUpperCase()

  return (
    <div className="space-y-6">
      <header className="flex flex-wrap items-start justify-between gap-4">
        <div>
          <p className="font-mono text-xs font-medium text-accent">{student.studentCode}</p>
          <h1 className="mt-1 text-2xl font-semibold tracking-tight text-primary">
            {student.firstName} {student.lastName}
          </h1>
          <div className="mt-2 flex flex-wrap items-center gap-2">
            <CredentialStatusBadge status={student.currentCredentialStatus} />
            <span
              className={`rounded border px-2 py-0.5 text-xs font-medium ${
                student.isActive
                  ? 'border-success/30 bg-success/10 text-success'
                  : 'border-danger/30 bg-danger/5 text-danger'
              }`}
            >
              {student.isActive ? 'Estudiante activo' : 'Estudiante inactivo'}
            </span>
          </div>
        </div>

        <div className="flex flex-wrap items-center gap-2">
          <Link
            to="/students"
            className="rounded-md border border-border bg-surface px-3.5 py-2 text-sm font-medium text-ink hover:bg-background"
          >
            Volver
          </Link>
          <Link
            to={`/students/${student.id}/edit`}
            className="rounded-md bg-primary px-4 py-2 text-sm font-medium text-surface hover:opacity-90"
          >
            Editar
          </Link>
        </div>
      </header>

      {actionError && (
        <div role="alert" className="rounded-md border border-danger/30 bg-danger/5 px-4 py-3 text-sm text-danger">
          {actionError}
        </div>
      )}
      {actionSuccess && (
        <div role="status" className="rounded-md border border-success/30 bg-success/10 px-4 py-3 text-sm text-success">
          {actionSuccess}
        </div>
      )}

      <div className="grid gap-6 lg:grid-cols-[240px_1fr]">
        <section className="space-y-3 rounded-md border border-border bg-surface p-5">
          <div className="mx-auto flex aspect-[3/4] w-44 items-center justify-center overflow-hidden rounded border border-border bg-background">
            {student.hasPhoto && student.photoUrl ? (
              <img
                src={`${student.photoUrl}?v=${photoVersion}`}
                alt={`Fotografía de ${student.firstName} ${student.lastName}`}
                className="h-full w-full object-cover"
              />
            ) : (
              <span className="text-2xl font-semibold text-muted">{initials}</span>
            )}
          </div>

          <div>
            <label
              htmlFor="detail-photo-upload"
              className={`block w-full cursor-pointer rounded-md border border-border bg-background px-3 py-2 text-center text-xs font-medium text-primary hover:bg-surface ${
                uploadingPhoto ? 'pointer-events-none opacity-60' : ''
              }`}
            >
              {uploadingPhoto ? 'Subiendo…' : student.hasPhoto ? 'Reemplazar fotografía' : 'Subir fotografía'}
            </label>
            <input
              id="detail-photo-upload"
              type="file"
              accept="image/jpeg,image/png,image/webp"
              onChange={handlePhotoChange}
              disabled={uploadingPhoto}
              className="sr-only"
            />
            <p className="mt-1.5 text-center text-[11px] text-muted">JPEG, PNG o WebP · Máx. 2 MB</p>
          </div>
        </section>

        <section className="space-y-6">
          <div className="rounded-md border border-border bg-surface px-5 py-2">
            <dl className="divide-y divide-border text-sm">
              <div className="flex flex-wrap justify-between gap-2 py-3">
                <dt className="text-muted">Número de documento</dt>
                <dd className="font-medium text-primary">{student.documentNumber}</dd>
              </div>
              <div className="flex flex-wrap justify-between gap-2 py-3">
                <dt className="text-muted">Correo electrónico</dt>
                <dd className="font-medium text-ink">{student.email}</dd>
              </div>
              <div className="flex flex-wrap justify-between gap-2 py-3">
                <dt className="text-muted">Teléfono</dt>
                <dd className="text-ink">{student.phone ?? 'No registrado'}</dd>
              </div>
              <div className="flex flex-wrap justify-between gap-2 py-3">
                <dt className="text-muted">Programa académico</dt>
                <dd className="font-medium text-primary">
                  {student.programCode} — {student.programName}
                </dd>
              </div>
              <div className="flex flex-wrap justify-between gap-2 py-3">
                <dt className="text-muted">Fecha de matrícula</dt>
                <dd className="text-ink">{student.enrollmentDate.slice(0, 10)}</dd>
              </div>
              <div className="flex flex-wrap justify-between gap-2 py-3">
                <dt className="text-muted">Última actualización (UTC)</dt>
                <dd className="text-ink">{new Date(student.updatedAt).toISOString()}</dd>
              </div>
              {student.deactivatedAt && (
                <div className="flex flex-wrap justify-between gap-2 py-3">
                  <dt className="text-muted">Desactivado en (UTC)</dt>
                  <dd className="font-medium text-danger">
                    {new Date(student.deactivatedAt).toISOString()}
                  </dd>
                </div>
              )}
            </dl>
          </div>

          <div className="rounded-md border border-border bg-surface">
            <div className="flex flex-wrap items-center justify-between gap-3 border-b border-border px-5 py-3.5">
              <div>
                <h2 className="text-sm font-semibold text-primary">Credenciales e historial</h2>
                <p className="text-xs text-muted">
                  Se preserva cada credencial emitida, reemplazada o revocada.
                </p>
              </div>
              {student.isActive &&
                !credentials.some((c) => c.status === 'Active' || c.status === 'Suspended') && (
                  <button
                    type="button"
                    disabled={issuingCredential}
                    onClick={handleIssueForStudent}
                    className="rounded-md bg-primary px-3.5 py-1.5 text-xs font-medium text-surface hover:opacity-90 disabled:opacity-60"
                  >
                    {issuingCredential ? 'Emitiendo…' : 'Emitir credencial'}
                  </button>
                )}
            </div>

            {!student.isActive && (
              <p className="border-b border-border bg-background/60 px-5 py-2.5 text-xs text-muted">
                Este estudiante está inactivo: no se pueden emitir ni renovar credenciales.
              </p>
            )}

            {credentials.length === 0 ? (
              <p className="px-5 py-4 text-sm text-muted">
                Este estudiante aún no tiene credenciales emitidas.
              </p>
            ) : (
              <ul className="divide-y divide-border">
                {credentials.map((cred) => (
                  <li key={cred.id} className="space-y-3 px-5 py-3.5 text-sm">
                    <div className="flex flex-wrap items-center justify-between gap-3">
                      <div className="min-w-0">
                        <div className="flex flex-wrap items-center gap-2">
                          <span className="font-mono text-xs font-semibold text-primary">
                            {cred.credentialNumber}
                          </span>
                          <CredentialStatusBadge status={cred.effectiveStatus} />
                          <Link
                            to={`/credentials/${cred.id}/card`}
                            className="text-xs font-medium text-primary hover:text-accent hover:underline"
                          >
                            Tarjeta / PDF
                          </Link>
                          {(cred.status === 'Active' || cred.status === 'Suspended') && (
                            <button
                              type="button"
                              onClick={() => setQrVisibleId((prev) => (prev === cred.id ? null : cred.id))}
                              className="text-xs font-medium text-accent hover:underline"
                            >
                              {qrVisibleId === cred.id ? 'Ocultar QR' : 'Ver QR'}
                            </button>
                          )}
                        </div>
                        <p className="mt-1 text-xs text-muted">
                          Emitida: {cred.issuedAt.slice(0, 10)} · Vence: {cred.expiresAt.slice(0, 10)}
                          {cred.replacedByCredentialNumber
                            ? ` · Reemplazada por ${cred.replacedByCredentialNumber}`
                            : ''}
                        </p>
                      </div>
                      <CredentialActions
                        credential={cred}
                        onChanged={(msg) => {
                          setActionSuccess(msg)
                          setRefreshTick((n) => n + 1)
                        }}
                        onError={(msg) => setActionError(msg || null)}
                      />
                    </div>
                    {qrVisibleId === cred.id && (
                      <div className="flex flex-wrap items-center gap-4 rounded border border-border bg-background/60 p-3">
                        <img
                          src={`/api/credentials/${cred.id}/qr?format=svg`}
                          alt={`Código QR de verificación para ${cred.credentialNumber}`}
                          className="h-28 w-28 rounded border border-border bg-surface p-1"
                        />
                        <p className="max-w-xs text-xs text-muted">
                          Este QR apunta únicamente a la URL de verificación autenticada. Quien lo escanee
                          debe iniciar sesión con rol Verifier o Admin.
                        </p>
                      </div>
                    )}
                  </li>
                ))}
              </ul>
            )}
          </div>

          {student.isActive && (
            <div className="rounded-md border border-danger/30 bg-surface p-5">
              <h2 className="text-sm font-semibold text-primary">Desactivación lógica</h2>
              <p className="mt-1 text-xs text-muted">
                Los registros de estudiantes nunca se eliminan físicamente. Desactivar impide emitir nuevas
                credenciales y hace que cualquier verificación retorne estudiante inactivo.
              </p>

              {!confirmDeactivate ? (
                <button
                  type="button"
                  onClick={() => setConfirmDeactivate(true)}
                  className="mt-4 rounded-md border border-danger px-3.5 py-2 text-xs font-medium text-danger hover:bg-danger/5"
                >
                  Desactivar estudiante
                </button>
              ) : (
                <div className="mt-4 flex flex-wrap items-center gap-3 rounded border border-danger/30 bg-danger/5 p-3">
                  <p className="text-xs font-medium text-danger">
                    ¿Confirmas la desactivación de {student.firstName} {student.lastName}?
                  </p>
                  <div className="flex gap-2">
                    <button
                      type="button"
                      disabled={deactivating}
                      onClick={handleDeactivate}
                      className="rounded bg-danger px-3 py-1.5 text-xs font-medium text-surface disabled:opacity-60"
                    >
                      {deactivating ? 'Desactivando…' : 'Sí, desactivar'}
                    </button>
                    <button
                      type="button"
                      disabled={deactivating}
                      onClick={() => setConfirmDeactivate(false)}
                      className="rounded border border-border bg-surface px-3 py-1.5 text-xs font-medium text-ink"
                    >
                      Cancelar
                    </button>
                  </div>
                </div>
              )}
            </div>
          )}
        </section>
      </div>
    </div>
  )
}
