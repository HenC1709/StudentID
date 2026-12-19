import { useState } from 'react'
import { NavLink, Outlet, useNavigate } from 'react-router'
import { useAuth } from '../context/authContext'
import { getNavItemsForRole } from '../routes/navigation'

export function AppLayout() {
  const { user, logout } = useAuth()
  const navigate = useNavigate()
  const [menuOpen, setMenuOpen] = useState(false)
  const [signingOut, setSigningOut] = useState(false)

  if (!user) {
    return null
  }

  const navItems = getNavItemsForRole(user.role)

  async function handleLogout() {
    setSigningOut(true)
    try {
      await logout()
      navigate('/login', { replace: true })
    } finally {
      setSigningOut(false)
    }
  }

  return (
    <div className="min-h-screen bg-background text-ink lg:flex">
      <header className="flex items-center justify-between border-b border-border bg-surface px-4 py-3 lg:hidden print:hidden">
        <div className="min-w-0">
          <p className="truncate text-[11px] font-medium tracking-wider text-accent uppercase">
            Northbridge Institute
          </p>
          <p className="truncate text-base font-semibold text-primary">StudentID</p>
        </div>
        <button
          type="button"
          onClick={() => setMenuOpen((open) => !open)}
          aria-expanded={menuOpen}
          aria-controls="primary-navigation"
          className="rounded-md border border-border px-3 py-1.5 text-sm font-medium text-primary hover:bg-background"
        >
          {menuOpen ? 'Cerrar' : 'Menú'}
        </button>
      </header>

      <aside
        id="primary-navigation"
        aria-label="Navegación principal"
        className={`${
          menuOpen ? 'block' : 'hidden'
        } border-b border-border bg-surface lg:flex lg:w-60 lg:shrink-0 lg:flex-col lg:border-r lg:border-b-0 print:hidden`}
      >
        <div className="hidden border-b border-border px-5 py-5 lg:block">
          <p className="text-[11px] font-medium tracking-wider text-accent uppercase">
            Northbridge Institute
          </p>
          <p className="mt-1 text-lg font-semibold tracking-tight text-primary">StudentID</p>
        </div>

        <nav className="flex-1 space-y-1 px-3 py-4">
          {navItems.map((item) => (
            <NavLink
              key={item.to}
              to={item.to}
              end={item.to === '/'}
              onClick={() => setMenuOpen(false)}
              className={({ isActive }) =>
                `block rounded-md px-3 py-2 text-sm font-medium transition-colors ${
                  isActive
                    ? 'bg-primary text-surface'
                    : 'text-ink hover:bg-background hover:text-primary'
                }`
              }
            >
              {item.label}
            </NavLink>
          ))}
        </nav>

        <div className="border-t border-border px-4 py-4">
          <p className="truncate text-sm font-medium text-primary">{user.fullName}</p>
          <p className="truncate text-xs text-muted">{user.email}</p>
          <div className="mt-2 flex items-center justify-between gap-2">
            <span className="inline-flex rounded border border-border bg-background px-2 py-0.5 text-xs font-medium text-accent">
              {user.role}
            </span>
            <button
              type="button"
              onClick={handleLogout}
              disabled={signingOut}
              className="text-xs font-medium text-danger hover:underline disabled:opacity-50"
            >
              {signingOut ? 'Saliendo…' : 'Cerrar sesión'}
            </button>
          </div>
        </div>
      </aside>

      <main className="min-w-0 flex-1 px-4 py-6 sm:px-6 lg:px-8 lg:py-8 print:p-0">
        <div className="mx-auto w-full max-w-5xl print:max-w-none">
          <Outlet />
        </div>
      </main>
    </div>
  )
}
