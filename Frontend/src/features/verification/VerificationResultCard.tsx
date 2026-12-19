import type { VerificationOutcome, VerificationResponse } from '../../types/verification'
import { CredentialStatusBadge } from '../students/CredentialStatusBadge'

const OUTCOME_META: Record<
  VerificationOutcome,
  { title: string; subtitle: string; bannerClass: string; badgeClass: string }
> = {
  valid: {
    title: 'Credencial válida',
    subtitle: 'La credencial está activa y vigente en los registros institucionales.',
    bannerClass: 'border-success/40 bg-success/10',
    badgeClass: 'text-success',
  },
  expired: {
    title: 'Credencial expirada',
    subtitle: 'La fecha de vencimiento de esta credencial ha expirado.',
    bannerClass: 'border-warning/50 bg-warning/10',
    badgeClass: 'text-warning',
  },
  suspended: {
    title: 'Credencial suspendida',
    subtitle: 'Esta credencial se encuentra suspendida y no es válida para identificación.',
    bannerClass: 'border-warning/50 bg-warning/10',
    badgeClass: 'text-warning',
  },
  revoked: {
    title: 'Credencial revocada',
    subtitle: 'Esta credencial fue revocada o reemplazada y no tiene validez.',
    bannerClass: 'border-danger/40 bg-danger/10',
    badgeClass: 'text-danger',
  },
  student_inactive: {
    title: 'Estudiante inactivo — No válida',
    subtitle: 'El estudiante asociado se encuentra inactivo en la institución.',
    bannerClass: 'border-danger/40 bg-danger/10',
    badgeClass: 'text-danger',
  },
  not_found: {
    title: 'Credencial no encontrada',
    subtitle: 'No existe ninguna credencial registrada con el código o token consultado.',
    bannerClass: 'border-danger/40 bg-danger/10',
    badgeClass: 'text-danger',
  },
}

export function VerificationResultCard({ result }: { result: VerificationResponse }) {
  const meta = OUTCOME_META[result.outcome]
  const cred = result.credential

  return (
    <section
      aria-label="Resultado de verificación"
      className="overflow-hidden rounded-md border border-border bg-surface"
    >
      <div className={`border-b px-5 py-4 ${meta.bannerClass}`}>
        <p className={`text-base font-semibold ${meta.badgeClass}`}>{meta.title}</p>
        <p className="mt-1 text-xs text-ink">{meta.subtitle}</p>
      </div>

      {cred ? (
        <div className="grid gap-5 p-5 sm:grid-cols-[144px_1fr]">
          <div className="mx-auto flex aspect-[3/4] w-36 items-center justify-center overflow-hidden rounded border border-border bg-background sm:mx-0">
            {cred.hasPhoto && cred.photoUrl ? (
              <img
                src={cred.photoUrl}
                alt={`Fotografía de ${cred.firstName} ${cred.lastName}`}
                className="h-full w-full object-cover"
              />
            ) : (
              <span className="text-xl font-semibold text-muted">
                {`${cred.firstName.charAt(0)}${cred.lastName.charAt(0)}`.toUpperCase()}
              </span>
            )}
          </div>

          <dl className="divide-y divide-border text-sm">
            <div className="flex flex-wrap justify-between gap-2 pb-2.5">
              <dt className="text-muted">Estudiante</dt>
              <dd className="font-semibold text-primary">
                {cred.firstName} {cred.lastName}
              </dd>
            </div>
            <div className="flex flex-wrap justify-between gap-2 py-2.5">
              <dt className="text-muted">Código estudiantil</dt>
              <dd className="font-mono text-xs font-medium text-primary">{cred.studentCode}</dd>
            </div>
            <div className="flex flex-wrap justify-between gap-2 py-2.5">
              <dt className="text-muted">Institución</dt>
              <dd className="font-medium text-ink">{cred.institutionName}</dd>
            </div>
            <div className="flex flex-wrap justify-between gap-2 py-2.5">
              <dt className="text-muted">Programa académico</dt>
              <dd className="font-medium text-ink">{cred.programName}</dd>
            </div>
            <div className="flex flex-wrap justify-between gap-2 py-2.5">
              <dt className="text-muted">Número de credencial</dt>
              <dd className="font-mono text-xs font-medium text-primary">{cred.credentialNumber}</dd>
            </div>
            <div className="flex flex-wrap items-center justify-between gap-2 py-2.5">
              <dt className="text-muted">Estado de credencial</dt>
              <dd>
                <CredentialStatusBadge status={cred.status} />
              </dd>
            </div>
            <div className="flex flex-wrap justify-between gap-2 pt-2.5">
              <dt className="text-muted">Fecha de vencimiento</dt>
              <dd className="font-medium text-ink">{cred.expiresAt.slice(0, 10)}</dd>
            </div>
          </dl>
        </div>
      ) : (
        <div className="p-5 text-sm text-muted">
          Verifica que el código QR o el número de credencial haya sido ingresado correctamente. Este intento
          quedó registrado en el historial de auditoría.
        </div>
      )}

      <footer className="border-t border-border bg-background/50 px-5 py-2.5 text-xs text-muted">
        Verificado (UTC): {new Date(result.checkedAt).toISOString()}
      </footer>
    </section>
  )
}
