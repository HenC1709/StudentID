import { useEffect, useState, type FormEvent } from 'react'
import { useAuth } from '../../context/authContext'
import {
  ApiError,
  createUser,
  listUsers,
  updateUserRole,
  updateUserStatus,
} from '../../services/api'
import type { UserRole } from '../../types/auth'
import type { UserListItem } from '../../types/users'

const ROLES: UserRole[] = ['Admin', 'Registrar', 'Verifier']

const ROLE_LABELS: Record<UserRole, string> = {
  Admin: 'Administrador',
  Registrar: 'Registro académico',
  Verifier: 'Verificador',
}

function sortUsers(items: UserListItem[]): UserListItem[] {
  return [...items].sort(
    (a, b) => a.fullName.localeCompare(b.fullName) || a.email.localeCompare(b.email),
  )
}

export function UsersPage() {
  const { user: currentUser } = useAuth()

  const [users, setUsers] = useState<UserListItem[]>([])
  const [loaded, setLoaded] = useState(false)
  const [loadError, setLoadError] = useState<string | null>(null)

  const [showCreate, setShowCreate] = useState(false)
  const [fullName, setFullName] = useState('')
  const [email, setEmail] = useState('')
  const [password, setPassword] = useState('')
  const [role, setRole] = useState<UserRole>('Registrar')
  const [creating, setCreating] = useState(false)

  const [busyUserId, setBusyUserId] = useState<string | null>(null)
  const [confirmDeactivateUser, setConfirmDeactivateUser] = useState<UserListItem | null>(null)
  const [feedbackError, setFeedbackError] = useState<string | null>(null)
  const [feedbackSuccess, setFeedbackSuccess] = useState<string | null>(null)

  useEffect(() => {
    const controller = new AbortController()

    listUsers(controller.signal)
      .then((data) => {
        if (!controller.signal.aborted) {
          setUsers(sortUsers(data))
          setLoadError(null)
          setLoaded(true)
        }
      })
      .catch((error: unknown) => {
        if (!controller.signal.aborted) {
          setLoadError(
            error instanceof ApiError ? error.message : 'No se pudieron cargar los usuarios.',
          )
          setLoaded(true)
        }
      })

    return () => controller.abort()
  }, [])

  async function handleCreateUser(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    setFeedbackError(null)
    setFeedbackSuccess(null)

    const trimmedName = fullName.trim()
    const trimmedEmail = email.trim()

    if (!trimmedName) {
      setFeedbackError('Ingresa el nombre completo del usuario.')
      return
    }
    if (!trimmedEmail || !trimmedEmail.includes('@')) {
      setFeedbackError('Ingresa un correo electrónico válido.')
      return
    }
    if (password.length < 8) {
      setFeedbackError('La contraseña inicial debe tener al menos 8 caracteres.')
      return
    }

    setCreating(true)
    try {
      const created = await createUser({
        fullName: trimmedName,
        email: trimmedEmail,
        password,
        role,
      })
      setUsers((prev) => sortUsers([...prev, created]))
      setFullName('')
      setEmail('')
      setPassword('')
      setRole('Registrar')
      setShowCreate(false)
      setFeedbackSuccess(`Usuario ${created.fullName} (${created.role}) creado correctamente.`)
    } catch (err) {
      setFeedbackError(err instanceof ApiError ? err.message : 'No se pudo crear el usuario.')
    } finally {
      setCreating(false)
    }
  }

  async function handleRoleChange(target: UserListItem, nextRole: UserRole) {
    if (nextRole === target.role) return
    setFeedbackError(null)
    setFeedbackSuccess(null)
    setBusyUserId(target.id)

    try {
      const updated = await updateUserRole(target.id, nextRole)
      setUsers((prev) => sortUsers(prev.map((u) => (u.id === updated.id ? updated : u))))
      setFeedbackSuccess(`Rol de ${updated.fullName} actualizado a ${updated.role}.`)
    } catch (err) {
      setFeedbackError(err instanceof ApiError ? err.message : 'No se pudo actualizar el rol.')
    } finally {
      setBusyUserId(null)
    }
  }

  async function handleStatusChange(target: UserListItem, nextIsActive: boolean) {
    setFeedbackError(null)
    setFeedbackSuccess(null)
    setBusyUserId(target.id)

    try {
      const updated = await updateUserStatus(target.id, nextIsActive)
      setUsers((prev) => sortUsers(prev.map((u) => (u.id === updated.id ? updated : u))))
      setConfirmDeactivateUser(null)
      setFeedbackSuccess(
        updated.isActive
          ? `Cuenta de ${updated.fullName} reactivada.`
          : `Cuenta de ${updated.fullName} desactivada. No podrá iniciar sesión.`,
      )
    } catch (err) {
      setFeedbackError(
        err instanceof ApiError ? err.message : 'No se pudo actualizar el estado del usuario.',
      )
    } finally {
      setBusyUserId(null)
    }
  }

  const loading = !loaded

  return (
    <div className="space-y-6">
      <header className="flex flex-wrap items-start justify-between gap-4">
        <div>
          <h1 className="text-2xl font-semibold tracking-tight text-primary">
            Gestión de usuarios
          </h1>
          <p className="mt-1 text-sm text-muted">
            Administración de cuentas institucionales, asignación de roles y activación lógica.
          </p>
        </div>

        <button
          type="button"
          aria-expanded={showCreate}
          onClick={() => {
            setShowCreate((prev) => !prev)
            setFeedbackError(null)
          }}
          className="rounded-md bg-primary px-4 py-2 text-sm font-medium text-surface hover:opacity-90"
        >
          {showCreate ? 'Cancelar alta' : 'Nuevo usuario'}
        </button>
      </header>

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

      {showCreate && (
        <form
          onSubmit={handleCreateUser}
          noValidate
          className="space-y-4 rounded-md border border-border bg-surface p-5"
        >
          <h2 className="text-base font-semibold text-primary">Registrar cuenta institucional</h2>

          <div className="grid gap-4 sm:grid-cols-2">
            <div>
              <label htmlFor="new-user-fullname" className="block text-sm font-medium text-primary">
                Nombre completo
              </label>
              <input
                id="new-user-fullname"
                type="text"
                maxLength={150}
                value={fullName}
                onChange={(e) => setFullName(e.target.value)}
                className="mt-1 w-full rounded-md border border-border bg-background px-3 py-2 text-sm text-ink focus:border-accent focus:outline-none"
              />
            </div>

            <div>
              <label htmlFor="new-user-email" className="block text-sm font-medium text-primary">
                Correo institucional
              </label>
              <input
                id="new-user-email"
                type="email"
                maxLength={256}
                value={email}
                onChange={(e) => setEmail(e.target.value)}
                className="mt-1 w-full rounded-md border border-border bg-background px-3 py-2 text-sm text-ink focus:border-accent focus:outline-none"
              />
            </div>

            <div>
              <label htmlFor="new-user-password" className="block text-sm font-medium text-primary">
                Contraseña inicial
              </label>
              <input
                id="new-user-password"
                type="password"
                autoComplete="new-password"
                value={password}
                onChange={(e) => setPassword(e.target.value)}
                className="mt-1 w-full rounded-md border border-border bg-background px-3 py-2 text-sm text-ink focus:border-accent focus:outline-none"
              />
              <p className="mt-1 text-xs text-muted">
                Mínimo 8 caracteres, incluyendo mayúscula, minúscula, número y símbolo.
              </p>
            </div>

            <div>
              <label htmlFor="new-user-role" className="block text-sm font-medium text-primary">
                Rol asignado
              </label>
              <select
                id="new-user-role"
                value={role}
                onChange={(e) => setRole(e.target.value as UserRole)}
                className="mt-1 w-full rounded-md border border-border bg-background px-3 py-2 text-sm text-ink focus:border-accent focus:outline-none"
              >
                {ROLES.map((item) => (
                  <option key={item} value={item}>
                    {item} — {ROLE_LABELS[item]}
                  </option>
                ))}
              </select>
            </div>
          </div>

          <div className="flex justify-end gap-2 border-t border-border pt-3">
            <button
              type="button"
              onClick={() => setShowCreate(false)}
              className="rounded-md border border-border bg-background px-3.5 py-2 text-sm font-medium text-ink hover:bg-border/30"
            >
              Cancelar
            </button>
            <button
              type="submit"
              disabled={creating}
              className="rounded-md bg-primary px-4 py-2 text-sm font-medium text-surface hover:opacity-90 disabled:opacity-60"
            >
              {creating ? 'Creando…' : 'Crear usuario'}
            </button>
          </div>
        </form>
      )}

      {confirmDeactivateUser && (
        <div
          role="alertdialog"
          aria-labelledby="confirm-deactivate-title"
          className="rounded-md border border-danger/40 bg-danger/5 p-4"
        >
          <p id="confirm-deactivate-title" className="text-sm font-semibold text-primary">
            ¿Desactivar la cuenta de {confirmDeactivateUser.fullName}?
          </p>
          <p className="mt-1 text-xs text-muted">
            El usuario ({confirmDeactivateUser.email}) no podrá iniciar sesión, pero su historial de
            auditoría se conservará intacto.
          </p>
          <div className="mt-3 flex flex-wrap gap-2">
            <button
              type="button"
              disabled={busyUserId === confirmDeactivateUser.id}
              onClick={() => handleStatusChange(confirmDeactivateUser, false)}
              className="rounded-md bg-danger px-3.5 py-1.5 text-xs font-medium text-surface hover:opacity-90 disabled:opacity-60"
            >
              {busyUserId === confirmDeactivateUser.id
                ? 'Desactivando…'
                : 'Confirmar desactivación'}
            </button>
            <button
              type="button"
              disabled={busyUserId === confirmDeactivateUser.id}
              onClick={() => setConfirmDeactivateUser(null)}
              className="rounded-md border border-border bg-surface px-3.5 py-1.5 text-xs font-medium text-ink hover:bg-background"
            >
              Cancelar
            </button>
          </div>
        </div>
      )}

      {loading && (
        <p role="status" className="text-sm text-muted">
          Cargando usuarios…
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

      {!loading && !loadError && (
        <section className="rounded-md border border-border bg-surface">
          {users.length === 0 ? (
            <p className="p-6 text-sm text-muted">No hay usuarios registrados.</p>
          ) : (
            <ul className="divide-y divide-border">
              {users.map((item) => {
                const isSelf = currentUser?.id === item.id
                const isBusy = busyUserId === item.id

                return (
                  <li
                    key={item.id}
                    className="flex flex-col gap-3 px-5 py-4 md:flex-row md:items-center md:justify-between"
                  >
                    <div className="min-w-0 space-y-0.5">
                      <div className="flex flex-wrap items-center gap-2">
                        <span className="font-medium text-primary">{item.fullName}</span>
                        {isSelf && (
                          <span className="rounded bg-accent/15 px-1.5 py-0.5 text-[11px] font-medium text-accent">
                            Tu cuenta
                          </span>
                        )}
                        <span
                          className={`rounded px-2 py-0.5 text-xs font-medium ${
                            item.isActive
                              ? 'bg-success/10 text-success'
                              : 'bg-danger/10 text-danger'
                          }`}
                        >
                          {item.isActive ? 'Activo' : 'Inactivo'}
                        </span>
                      </div>
                      <p className="truncate text-xs text-muted">
                        {item.email} · Creado {item.createdAt.slice(0, 10)}
                      </p>
                    </div>

                    <div className="flex flex-wrap items-center gap-3">
                      <select
                        aria-label={`Rol de ${item.fullName}`}
                        value={item.role}
                        disabled={isSelf || isBusy}
                        onChange={(e) => handleRoleChange(item, e.target.value as UserRole)}
                        className="rounded-md border border-border bg-background px-2.5 py-1.5 text-xs font-medium text-ink focus:border-accent focus:outline-none disabled:cursor-not-allowed disabled:opacity-60"
                      >
                        {ROLES.map((r) => (
                          <option key={r} value={r}>
                            {r}
                          </option>
                        ))}
                      </select>

                      {item.isActive ? (
                        <button
                          type="button"
                          disabled={isSelf || isBusy}
                          onClick={() => setConfirmDeactivateUser(item)}
                          className="rounded-md border border-danger/30 bg-surface px-3 py-1.5 text-xs font-medium text-danger hover:bg-danger/5 disabled:cursor-not-allowed disabled:opacity-50"
                        >
                          Desactivar
                        </button>
                      ) : (
                        <button
                          type="button"
                          disabled={isSelf || isBusy}
                          onClick={() => handleStatusChange(item, true)}
                          className="rounded-md border border-success/40 bg-surface px-3 py-1.5 text-xs font-medium text-success hover:bg-success/5 disabled:cursor-not-allowed disabled:opacity-50"
                        >
                          Reactivar
                        </button>
                      )}
                    </div>
                  </li>
                )
              })}
            </ul>
          )}
        </section>
      )}
    </div>
  )
}
