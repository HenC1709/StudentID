import { useEffect, useState, type ChangeEvent, type FormEvent } from 'react'
import {
  ApiError,
  fetchInstitutionSettings,
  notifyInstitutionBrandingUpdated,
  updateInstitutionSettings,
  uploadInstitutionLogo,
} from '../../services/api'
import type { InstitutionSettings } from '../../types/auth'

const MAX_LOGO_BYTES = 2 * 1024 * 1024
const ALLOWED_MIME_TYPES = new Set(['image/jpeg', 'image/png', 'image/webp'])

function buildMonogram(name: string): string {
  const words = name.trim().split(/\s+/).filter(Boolean)
  if (words.length >= 2) {
    return `${words[0][0]}${words[1][0]}`.toUpperCase()
  }
  return name.slice(0, 2).toUpperCase() || 'ID'
}

export function InstitutionSettingsPage() {
  const [settings, setSettings] = useState<InstitutionSettings | null>(null)
  const [loaded, setLoaded] = useState(false)
  const [loadError, setLoadError] = useState<string | null>(null)

  const [institutionName, setInstitutionName] = useState('')
  const [validityMonths, setValidityMonths] = useState('12')
  const [verificationInstructions, setVerificationInstructions] = useState('')

  const [saving, setSaving] = useState(false)
  const [uploadingLogo, setUploadingLogo] = useState(false)
  const [logoVersion, setLogoVersion] = useState(0)
  const [feedbackError, setFeedbackError] = useState<string | null>(null)
  const [feedbackSuccess, setFeedbackSuccess] = useState<string | null>(null)

  useEffect(() => {
    const controller = new AbortController()

    fetchInstitutionSettings(controller.signal)
      .then((data) => {
        if (!controller.signal.aborted) {
          setSettings(data)
          setInstitutionName(data.institutionName)
          setValidityMonths(String(data.defaultCredentialValidityMonths))
          setVerificationInstructions(data.verificationInstructions)
          setLoadError(null)
          setLoaded(true)
        }
      })
      .catch((error: unknown) => {
        if (!controller.signal.aborted) {
          setLoadError(
            error instanceof ApiError ? error.message : 'No se pudo cargar la configuración.',
          )
          setLoaded(true)
        }
      })

    return () => controller.abort()
  }, [])

  async function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    setFeedbackError(null)
    setFeedbackSuccess(null)

    const trimmedName = institutionName.trim()
    const trimmedInstructions = verificationInstructions.trim()
    const parsedMonths = Number.parseInt(validityMonths, 10)

    if (!trimmedName) {
      setFeedbackError('El nombre de la institución es obligatorio.')
      return
    }
    if (!Number.isInteger(parsedMonths) || parsedMonths < 1 || parsedMonths > 120) {
      setFeedbackError('La vigencia predeterminada debe ser un número entero entre 1 y 120 meses.')
      return
    }
    if (!trimmedInstructions) {
      setFeedbackError('Las instrucciones de verificación son obligatorias.')
      return
    }

    setSaving(true)
    try {
      const updated = await updateInstitutionSettings({
        institutionName: trimmedName,
        defaultCredentialValidityMonths: parsedMonths,
        verificationInstructions: trimmedInstructions,
      })
      setSettings(updated)
      setInstitutionName(updated.institutionName)
      setValidityMonths(String(updated.defaultCredentialValidityMonths))
      setVerificationInstructions(updated.verificationInstructions)
      notifyInstitutionBrandingUpdated({
        institutionName: updated.institutionName,
        hasLogo: updated.hasLogo,
        logoUrl: updated.logoUrl,
        updatedAt: updated.updatedAt,
      })
      setFeedbackSuccess('Configuración institucional guardada correctamente.')
    } catch (err) {
      setFeedbackError(
        err instanceof ApiError ? err.message : 'No se pudo guardar la configuración.',
      )
    } finally {
      setSaving(false)
    }
  }

  async function handleLogoChange(event: ChangeEvent<HTMLInputElement>) {
    const file = event.target.files?.[0]
    event.target.value = ''
    if (!file) return

    setFeedbackError(null)
    setFeedbackSuccess(null)

    if (!ALLOWED_MIME_TYPES.has(file.type)) {
      setFeedbackError('Formato no permitido. Solo se aceptan imágenes JPEG, PNG o WebP.')
      return
    }
    if (file.size > MAX_LOGO_BYTES) {
      setFeedbackError('El logotipo supera el tamaño máximo permitido de 2 MB.')
      return
    }

    setUploadingLogo(true)
    try {
      const updated = await uploadInstitutionLogo(file)
      setSettings(updated)
      setLogoVersion((v) => v + 1)
      notifyInstitutionBrandingUpdated({
        institutionName: updated.institutionName,
        hasLogo: updated.hasLogo,
        logoUrl: updated.logoUrl,
        updatedAt: updated.updatedAt,
      })
      setFeedbackSuccess(
        'Logotipo actualizado. Se reflejará en la barra institucional, el estudio CR80 y los PDFs exportados.',
      )
    } catch (err) {
      setFeedbackError(err instanceof ApiError ? err.message : 'No se pudo subir el logotipo.')
    } finally {
      setUploadingLogo(false)
    }
  }

  const loading = !loaded

  return (
    <div className="space-y-6">
      <header>
        <h1 className="text-2xl font-semibold tracking-tight text-primary">
          Configuración institucional
        </h1>
        <p className="mt-1 text-sm text-muted">
          Identidad, vigencia predeterminada de nuevas credenciales e instrucciones impresas en el
          reverso de las tarjetas CR80.
        </p>
      </header>

      {loading && (
        <p role="status" className="text-sm text-muted">
          Cargando configuración…
        </p>
      )}

      {loadError && (
        <div
          role="alert"
          className="rounded-md border border-danger/30 bg-danger/5 px-4 py-3 text-sm text-danger"
        >
          {loadError}
        </div>
      )}

      {feedbackError && (
        <div
          role="alert"
          className="rounded-md border border-danger/30 bg-danger/5 px-4 py-3 text-sm text-danger"
        >
          {feedbackError}
        </div>
      )}

      {feedbackSuccess && (
        <div
          role="status"
          className="rounded-md border border-success/30 bg-success/5 px-4 py-3 text-sm text-success"
        >
          {feedbackSuccess}
        </div>
      )}

      {settings && (
        <div className="grid gap-6 lg:grid-cols-[minmax(0,2fr)_minmax(260px,1fr)]">
          <form
            onSubmit={handleSubmit}
            noValidate
            className="space-y-5 rounded-md border border-border bg-surface p-6"
          >
            <div>
              <label
                htmlFor="institution-name"
                className="block text-sm font-medium text-primary"
              >
                Nombre de la institución
              </label>
              <input
                id="institution-name"
                type="text"
                maxLength={200}
                value={institutionName}
                onChange={(e) => setInstitutionName(e.target.value)}
                className="mt-1.5 w-full rounded-md border border-border bg-background px-3 py-2 text-sm text-ink focus:border-accent focus:outline-none"
              />
            </div>

            <div>
              <label
                htmlFor="default-validity-months"
                className="block text-sm font-medium text-primary"
              >
                Vigencia predeterminada (meses)
              </label>
              <input
                id="default-validity-months"
                type="number"
                min={1}
                max={120}
                step={1}
                value={validityMonths}
                onChange={(e) => setValidityMonths(e.target.value)}
                className="mt-1.5 w-full max-w-44 rounded-md border border-border bg-background px-3 py-2 text-sm text-ink focus:border-accent focus:outline-none"
              />
              <p className="mt-1 text-xs text-muted">
                Se aplica por defecto al emitir o renovar credenciales cuando no se indica una fecha
                manual (1 a 120 meses).
              </p>
            </div>

            <div>
              <label
                htmlFor="verification-instructions"
                className="block text-sm font-medium text-primary"
              >
                Instrucciones de verificación
              </label>
              <textarea
                id="verification-instructions"
                rows={4}
                maxLength={1000}
                value={verificationInstructions}
                onChange={(e) => setVerificationInstructions(e.target.value)}
                className="mt-1.5 w-full rounded-md border border-border bg-background px-3 py-2 text-sm text-ink focus:border-accent focus:outline-none"
              />
              <p className="mt-1 text-xs text-muted">
                Texto impreso en el reverso de la credencial junto al código QR institucional.
              </p>
            </div>

            <div className="flex flex-wrap items-center justify-between gap-3 border-t border-border pt-4">
              <p className="text-xs text-muted">
                Última actualización (UTC):{' '}
                <span className="font-mono text-ink">
                  {new Date(settings.updatedAt).toISOString().replace('T', ' ').slice(0, 19)}Z
                </span>
              </p>
              <button
                type="submit"
                disabled={saving}
                className="rounded-md bg-primary px-4 py-2 text-sm font-medium text-surface hover:opacity-90 disabled:opacity-60"
              >
                {saving ? 'Guardando…' : 'Guardar cambios'}
              </button>
            </div>
          </form>

          <section className="flex flex-col justify-between space-y-5 rounded-md border border-border bg-surface p-6">
            <div className="space-y-4">
              <div>
                <h2 className="text-base font-semibold text-primary">Logotipo institucional</h2>
                <p className="mt-1 text-xs text-muted">
                  Se muestra en la cabecera de la credencial CR80 y en los PDFs exportados.
                </p>
              </div>

              <div className="flex items-center gap-4 rounded-md border border-border bg-background p-4">
                <div className="flex h-16 w-16 shrink-0 items-center justify-center overflow-hidden rounded-md border border-border bg-surface p-1.5">
                  {settings.hasLogo && settings.logoUrl ? (
                    <img
                      src={`${settings.logoUrl}?v=${logoVersion}`}
                      alt={`Logotipo de ${settings.institutionName}`}
                      className="h-full w-full object-contain"
                    />
                  ) : (
                    <span className="flex h-full w-full items-center justify-center rounded-sm bg-accent text-base font-bold text-surface">
                      {buildMonogram(settings.institutionName)}
                    </span>
                  )}
                </div>
                <div className="min-w-0 text-xs text-muted">
                  <p className="font-medium text-primary">
                    {settings.hasLogo ? 'Logotipo cargado' : 'Usando monograma predeterminado'}
                  </p>
                  <p className="mt-1">Formatos: JPEG, PNG o WebP. Tamaño máximo: 2 MB.</p>
                </div>
              </div>
            </div>

            <div>
              <label
                htmlFor="institution-logo-upload"
                className={`inline-flex cursor-pointer items-center justify-center rounded-md border border-border bg-background px-4 py-2 text-sm font-medium text-primary hover:bg-border/30 ${
                  uploadingLogo ? 'pointer-events-none opacity-60' : ''
                }`}
              >
                {uploadingLogo ? 'Subiendo logotipo…' : 'Subir logotipo'}
              </label>
              <input
                id="institution-logo-upload"
                type="file"
                accept="image/jpeg,image/png,image/webp"
                disabled={uploadingLogo}
                onChange={handleLogoChange}
                className="sr-only"
              />
            </div>
          </section>
        </div>
      )}
    </div>
  )
}
