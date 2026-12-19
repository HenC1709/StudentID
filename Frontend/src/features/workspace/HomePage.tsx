import { Link } from 'react-router'
import { useAuth } from '../../context/authContext'
import { getNavItemsForRole } from '../../routes/navigation'

export function HomePage() {
  const { user } = useAuth()

  if (!user) {
    return null
  }

  const accessibleModules = getNavItemsForRole(user.role).filter((item) => item.to !== '/')

  return (
    <div className="space-y-6">
      <header>
        <h1 className="text-2xl font-semibold tracking-tight text-primary">
          Bienvenido, {user.fullName}
        </h1>
        <p className="mt-1 text-sm text-muted">
          Sesión autenticada con rol <span className="font-medium text-primary">{user.role}</span>.
          Las métricas del dashboard se conectarán en el Sprint 7.
        </p>
      </header>

      <section
        aria-label="Módulos autorizados"
        className="rounded-md border border-border bg-surface"
      >
        <div className="border-b border-border px-5 py-3">
          <h2 className="text-sm font-semibold text-primary">Secciones disponibles para tu rol</h2>
        </div>
        <ul className="divide-y divide-border">
          {accessibleModules.map((item) => (
            <li key={item.to} className="flex items-center justify-between gap-4 px-5 py-3 text-sm">
              <span className="font-medium text-ink">{item.label}</span>
              <Link to={item.to} className="text-accent hover:underline">
                Abrir
              </Link>
            </li>
          ))}
        </ul>
      </section>
    </div>
  )
}
