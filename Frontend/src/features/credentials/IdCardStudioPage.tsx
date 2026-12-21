import { useEffect, useState } from 'react'
import { Link, useParams } from 'react-router'
import { ApiError, downloadCredentialPdf, getCredentialCard } from '../../services/api'
import type { CredentialCardPreview } from '../../types/credentials'
import { CredentialStatusBadge } from '../students/CredentialStatusBadge'

type SideView = 'both' | 'front' | 'back'

function buildMonogram(name: string): string {
  const words = name.trim().split(/\s+/).filter(Boolean)
  if (words.length >= 2) {
    return `${words[0][0]}${words[1][0]}`.toUpperCase()
  }
  return name.slice(0, 2).toUpperCase() || 'ID'
}

export function IdCardStudioPage() {
  const { id } = useParams()
  const [card, setCard] = useState<CredentialCardPreview | null>(null)
  const [loadedId, setLoadedId] = useState<string | null>(null)
  const [error, setError] = useState<string | null>(null)

  const [view, setView] = useState<SideView>('both')
  const [exporting, setExporting] = useState(false)
  const [exportError, setExportError] = useState<string | null>(null)

  const loading = Boolean(id) && loadedId !== id

  useEffect(() => {
    if (!id) return
    const controller = new AbortController()

    getCredentialCard(id, controller.signal)
      .then((data) => {
        if (!controller.signal.aborted) {
          setCard(data)
          setError(null)
          setLoadedId(id)
        }
      })
      .catch((err: unknown) => {
        if (!controller.signal.aborted) {
          setCard(null)
          setError(err instanceof ApiError ? err.message : 'No se pudo cargar la tarjeta.')
          setLoadedId(id)
        }
      })

    return () => controller.abort()
  }, [id])

  async function handleExportPdf() {
    if (!card) return
    setExportError(null)
    setExporting(true)

    try {
      const { blob, fileName } = await downloadCredentialPdf(
        card.credentialId,
        `${card.credentialNumber}.pdf`,
      )
      const objectUrl = URL.createObjectURL(blob)
      const anchor = document.createElement('a')
      anchor.href = objectUrl
      anchor.download = fileName
      document.body.appendChild(anchor)
      anchor.click()
      anchor.remove()
      URL.revokeObjectURL(objectUrl)
    } catch (err) {
      setExportError(err instanceof ApiError ? err.message : 'No se pudo exportar el PDF.')
    } finally {
      setExporting(false)
    }
  }

  if (loading) {
    return (
      <p role="status" className="text-sm text-muted">
        Cargando vista previa de credencial…
      </p>
    )
  }

  if (error || !card) {
    return (
      <div className="space-y-4">
        <div role="alert" className="rounded-md border border-danger/30 bg-danger/5 px-4 py-3 text-sm text-danger">
          {error ?? 'Credencial no encontrada.'}
        </div>
        <Link to="/credentials" className="text-sm font-medium text-accent hover:underline">
          Volver a credenciales
        </Link>
      </div>
    )
  }

  const monogram = buildMonogram(card.institutionName)
  const initials = `${card.studentFirstName.charAt(0)}${card.studentLastName.charAt(0)}`.toUpperCase()
  const showFront = view === 'both' || view === 'front'
  const showBack = view === 'both' || view === 'back'

  return (
    <div className="space-y-6 print:space-y-0">
      <header className="flex flex-wrap items-start justify-between gap-4 print:hidden">
        <div>
          <div className="flex flex-wrap items-center gap-2">
            <span className="font-mono text-xs font-medium text-accent">{card.credentialNumber}</span>
            <CredentialStatusBadge status={card.effectiveStatus} />
          </div>
          <h1 className="mt-1 text-2xl font-semibold tracking-tight text-primary">
            Estudio de credencial (CR80)
          </h1>
          <p className="mt-1 text-sm text-muted">
            Dimensiones físicas exactas: {card.cardWidthMm.toFixed(2)} mm × {card.cardHeightMm.toFixed(2)} mm
            (una página por cara en PDF).
          </p>
        </div>

        <div className="flex flex-wrap items-center gap-2">
          <Link
            to={`/students/${card.studentId}`}
            className="rounded-md border border-border bg-surface px-3.5 py-2 text-sm font-medium text-ink hover:bg-background"
          >
            Ver estudiante
          </Link>
          <button
            type="button"
            onClick={() => window.print()}
            className="rounded-md border border-border bg-surface px-3.5 py-2 text-sm font-medium text-primary hover:bg-background"
          >
            Imprimir
          </button>
          <button
            type="button"
            disabled={exporting}
            onClick={handleExportPdf}
            className="rounded-md bg-primary px-4 py-2 text-sm font-medium text-surface hover:opacity-90 disabled:opacity-60"
          >
            {exporting ? 'Generando PDF…' : 'Exportar PDF'}
          </button>
        </div>
      </header>

      {card.effectiveStatus !== 'Active' && (
        <div
          role="status"
          className="rounded-md border border-warning/40 bg-warning/10 px-4 py-3 text-sm text-primary print:hidden"
        >
          Aviso: esta credencial no está vigente actualmente (estado: <strong>{card.effectiveStatus}</strong>).
          La verificación institucional la rechazará aunque se imprima.
        </div>
      )}

      {exportError && (
        <div
          role="alert"
          className="rounded-md border border-danger/30 bg-danger/5 px-4 py-3 text-sm text-danger print:hidden"
        >
          {exportError}
        </div>
      )}

      <div className="flex flex-wrap items-center justify-between gap-3 print:hidden">
        <div role="group" aria-label="Selector de cara" className="inline-flex rounded-md border border-border bg-surface p-0.5">
          {(
            [
              ['both', 'Frente y reverso'],
              ['front', 'Solo frente'],
              ['back', 'Solo reverso'],
            ] as const
          ).map(([key, label]) => (
            <button
              key={key}
              type="button"
              onClick={() => setView(key)}
              aria-pressed={view === key}
              className={`rounded px-3 py-1.5 text-xs font-medium transition-colors ${
                view === key ? 'bg-primary text-surface' : 'text-ink hover:bg-background'
              }`}
            >
              {label}
            </button>
          ))}
        </div>
        <span className="text-xs text-muted">Proporción CR80 (1.586:1)</span>
      </div>

      <div className="grid gap-8 xl:grid-cols-2 print:block">
        {showFront && (
          <div className="space-y-2 print:space-y-0">
            <p className="text-xs font-semibold tracking-wider text-muted uppercase print:hidden">
              Frente
            </p>
            <article
              aria-label="Frente de la credencial"
              className="cr80-print-card mx-auto flex aspect-8560/5398 w-full max-w-110 flex-col overflow-hidden rounded-lg border border-border bg-surface shadow-sm print:mx-0 print:max-w-none"
            >
              <div className="flex items-center gap-3 bg-primary px-4 py-2.5">
                {card.hasInstitutionLogo && card.institutionLogoUrl ? (
                  <div className="flex h-8 w-8 shrink-0 items-center justify-center overflow-hidden rounded-sm bg-surface p-0.5">
                    <img
                      src={card.institutionLogoUrl}
                      alt={`Logotipo de ${card.institutionName}`}
                      className="h-full w-full object-contain"
                    />
                  </div>
                ) : (
                  <div className="flex h-8 w-8 shrink-0 items-center justify-center rounded-sm bg-accent text-xs font-bold text-surface">
                    {monogram}
                  </div>
                )}
                <div className="min-w-0">
                  <p className="truncate text-sm font-semibold text-surface">{card.institutionName}</p>
                  <p className="text-[10px] tracking-widest text-border uppercase">
                    Student Identification
                  </p>
                </div>
              </div>
              <div className="h-1 bg-accent" />

              <div className="flex flex-1 items-center gap-4 px-4 py-3">
                <div className="flex aspect-10/13 w-6/25 shrink-0 items-center justify-center overflow-hidden rounded-sm border border-border bg-background">
                  {card.hasPhoto && card.studentPhotoUrl ? (
                    <img
                      src={card.studentPhotoUrl}
                      alt={`Fotografía de ${card.studentFirstName} ${card.studentLastName}`}
                      className="h-full w-full object-cover"
                    />
                  ) : (
                    <span className="text-base font-semibold text-muted">{initials}</span>
                  )}
                </div>

                <div className="min-w-0 flex-1 space-y-2">
                  <p className="line-clamp-2 text-base leading-tight font-semibold text-primary">
                    {card.studentFirstName} {card.studentLastName}
                  </p>
                  <div>
                    <p className="text-[9px] font-medium tracking-wider text-muted uppercase">
                      Student Code
                    </p>
                    <p className="font-mono text-xs font-semibold text-primary">{card.studentCode}</p>
                  </div>
                  <div>
                    <p className="text-[9px] font-medium tracking-wider text-muted uppercase">
                      Academic Program
                    </p>
                    <p className="line-clamp-2 text-xs leading-snug text-ink">
                      {card.programName} ({card.programCode})
                    </p>
                  </div>
                </div>
              </div>

              <div className="flex items-center justify-between gap-2 border-t border-border bg-background px-4 py-1.5 text-[10px]">
                <span className="truncate text-muted">{card.institutionName}</span>
                <span className="shrink-0 font-mono font-semibold text-primary">
                  {card.credentialNumber}
                </span>
              </div>
            </article>
          </div>
        )}

        {showBack && (
          <div className="space-y-2 print:space-y-0">
            <p className="text-xs font-semibold tracking-wider text-muted uppercase print:hidden">
              Reverso
            </p>
            <article
              aria-label="Reverso de la credencial"
              className="cr80-print-card mx-auto flex aspect-8560/5398 w-full max-w-110 flex-col overflow-hidden rounded-lg border border-border bg-surface shadow-sm print:mx-0 print:max-w-none"
            >
              <div className="h-2.5 bg-primary" />

              <div className="flex flex-1 items-center gap-4 px-4 py-3">
                <div className="flex w-[31%] shrink-0 flex-col items-center">
                  <div className="aspect-square w-full rounded-sm border border-border bg-surface p-1.5">
                    <img
                      src={card.qrCodeUrl}
                      alt={`Código QR de ${card.credentialNumber}`}
                      className="h-full w-full object-contain"
                    />
                  </div>
                  <span className="mt-1 text-[8px] font-medium tracking-wider text-muted uppercase">
                    Scan to verify
                  </span>
                </div>

                <div className="min-w-0 flex-1 space-y-2.5">
                  <div>
                    <p className="text-[9px] font-medium tracking-wider text-muted uppercase">
                      Credential Number
                    </p>
                    <p className="font-mono text-sm font-semibold text-primary">
                      {card.credentialNumber}
                    </p>
                  </div>

                  <div className="grid grid-cols-2 gap-2">
                    <div>
                      <p className="text-[9px] font-medium tracking-wider text-muted uppercase">
                        Issued
                      </p>
                      <p className="text-xs font-semibold text-ink">{card.issuedAt.slice(0, 10)}</p>
                    </div>
                    <div>
                      <p className="text-[9px] font-medium tracking-wider text-muted uppercase">
                        Expires
                      </p>
                      <p className="text-xs font-semibold text-ink">{card.expiresAt.slice(0, 10)}</p>
                    </div>
                  </div>

                  <p className="line-clamp-4 border-t border-border pt-2 text-[10px] leading-snug text-muted">
                    {card.verificationInstructions}
                  </p>
                </div>
              </div>

              <div className="border-t border-border bg-background px-4 py-1.5 text-[9px] text-muted">
                {card.institutionName} · Authorized Institutional Verification Only
              </div>
            </article>
          </div>
        )}
      </div>
    </div>
  )
}
