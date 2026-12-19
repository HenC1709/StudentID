import type { CredentialEffectiveStatus } from '../../types/credentials'
import type { CredentialStatusValue } from '../../types/students'

type BadgeStatus = CredentialStatusValue | CredentialEffectiveStatus

const STATUS_META: Record<BadgeStatus, { label: string; className: string }> = {
  Active: {
    label: 'Vigente',
    className: 'border-success/30 bg-success/10 text-success',
  },
  Expired: {
    label: 'Expirada',
    className: 'border-warning/40 bg-warning/10 text-warning',
  },
  Suspended: {
    label: 'Suspendida',
    className: 'border-warning/40 bg-warning/10 text-warning',
  },
  Revoked: {
    label: 'Revocada',
    className: 'border-danger/30 bg-danger/10 text-danger',
  },
  Superseded: {
    label: 'Reemplazada',
    className: 'border-border bg-background text-muted',
  },
  None: {
    label: 'Sin credencial',
    className: 'border-border bg-background text-muted',
  },
}

export function CredentialStatusBadge({ status }: { status: BadgeStatus }) {
  const meta = STATUS_META[status] ?? STATUS_META.None
  return (
    <span className={`inline-flex rounded border px-2 py-0.5 text-xs font-medium ${meta.className}`}>
      {meta.label}
    </span>
  )
}
