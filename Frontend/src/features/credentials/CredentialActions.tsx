import { useState } from 'react'
import { useAuth } from '../../context/authContext'
import {
  ApiError,
  reactivateCredential,
  renewCredential,
  revokeCredential,
  suspendCredential,
} from '../../services/api'
import type { CredentialRecord } from '../../types/credentials'

interface CredentialActionsProps {
  credential: CredentialRecord
  onChanged: (message: string) => void
  onError: (message: string) => void
}

type PendingConfirm = 'suspend' | 'revoke' | null

export function CredentialActions({ credential, onChanged, onError }: CredentialActionsProps) {
  const { user } = useAuth()
  const [confirming, setConfirming] = useState<PendingConfirm>(null)
  const [busy, setBusy] = useState(false)

  const isAdmin = user?.role === 'Admin'
  const canRenew = credential.status === 'Active' && credential.studentIsActive
  const canSuspend = credential.status === 'Active'
  const canReactivate = isAdmin && credential.status === 'Suspended' && credential.studentIsActive
  const canRevoke = isAdmin && (credential.status === 'Active' || credential.status === 'Suspended')

  if (!canRenew && !canSuspend && !canReactivate && !canRevoke) {
    return <span className="text-xs text-muted">Histórica</span>
  }

  async function runAction(action: () => Promise<CredentialRecord>, successText: (c: CredentialRecord) => string) {
    setBusy(true)
    onError('')
    try {
      const updated = await action()
      setConfirming(null)
      onChanged(successText(updated))
    } catch (err) {
      onError(err instanceof ApiError ? err.message : 'No se pudo completar la operación.')
    } finally {
      setBusy(false)
    }
  }

  if (confirming) {
    const isRevoke = confirming === 'revoke'
    return (
      <div className="flex flex-wrap items-center justify-end gap-1.5">
        <span className="text-xs font-medium text-danger">
          {isRevoke ? '¿Revocar permanentemente?' : '¿Suspender credencial?'}
        </span>
        <button
          type="button"
          disabled={busy}
          onClick={() =>
            void runAction(
              () => (isRevoke ? revokeCredential(credential.id) : suspendCredential(credential.id)),
              (c) =>
                isRevoke
                  ? `Credencial ${c.credentialNumber} revocada permanentemente.`
                  : `Credencial ${c.credentialNumber} suspendida.`,
            )
          }
          className="rounded bg-danger px-2.5 py-1 text-xs font-medium text-surface disabled:opacity-50"
        >
          {busy ? 'Procesando…' : 'Confirmar'}
        </button>
        <button
          type="button"
          disabled={busy}
          onClick={() => setConfirming(null)}
          className="rounded border border-border bg-surface px-2.5 py-1 text-xs font-medium text-ink"
        >
          Cancelar
        </button>
      </div>
    )
  }

  return (
    <div className="flex flex-wrap items-center justify-end gap-2">
      {canRenew && (
        <button
          type="button"
          disabled={busy}
          onClick={() =>
            void runAction(
              () => renewCredential(credential.id),
              (c) => `Credencial renovada. Nuevo número: ${c.credentialNumber}.`,
            )
          }
          className="text-xs font-medium text-accent hover:underline disabled:opacity-50"
        >
          Renovar
        </button>
      )}
      {canSuspend && (
        <button
          type="button"
          disabled={busy}
          onClick={() => setConfirming('suspend')}
          className="text-xs font-medium text-warning hover:underline disabled:opacity-50"
        >
          Suspender
        </button>
      )}
      {canReactivate && (
        <button
          type="button"
          disabled={busy}
          onClick={() =>
            void runAction(
              () => reactivateCredential(credential.id),
              (c) => `Credencial ${c.credentialNumber} reactivada.`,
            )
          }
          className="text-xs font-medium text-success hover:underline disabled:opacity-50"
        >
          Reactivar
        </button>
      )}
      {canRevoke && (
        <button
          type="button"
          disabled={busy}
          onClick={() => setConfirming('revoke')}
          className="text-xs font-medium text-danger hover:underline disabled:opacity-50"
        >
          Revocar
        </button>
      )}
    </div>
  )
}
