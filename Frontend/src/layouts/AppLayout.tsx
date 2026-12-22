import { useEffect, useState } from 'react'
import { NavLink, Outlet, useNavigate } from 'react-router'
import { useAuth } from '../context/authContext'
import { getNavItemsForRole } from '../routes/navigation'
import { fetchInstitutionBranding, INSTITUTION_BRANDING_EVENT } from '../services/api'
import type { InstitutionBranding } from '../types/auth'

const DEFAULT_BRANDING: InstitutionBranding = {
  institutionName: 'Northbridge Institute',
  hasLogo: false,
  logoUrl: null,
  updatedAt: '',
}

function buildMonogram(name: string): string {
  const words = name.trim().split(/\s+/).filter(Boolean)
  if (words.length >= 2) {
    return `${words[0][0]}${words[1][0]}`.toUpperCase()
  }
  return name.slice(0, 2).toUpperCase() || 'IN'
}

function InstitutionBrand({ branding, compact = false }: { branding: InstitutionBranding; compact?: boolean }) {
  const logoSrc =
    branding.hasLogo && branding.logoUrl
      ? `${branding.logoUrl}${branding.updatedAt ? `?v=${encodeURIComponent(branding.updatedAt)}` : ''}`
      : null

  return (
    <div className="flex min-w-0 items-center gap-2.5">
      <div
        className={`flex shrink-0 items-center justify-center overflow-hidden rounded-md border border-border ${
          logoSrc ? 'bg-surface p-1' : 'bg-primary text-surface'
        } ${compact ? 'h-8 w-8' : 'h-9 w-9'}`}
      >
        {logoSrc ? (
          <img
            src={logoSrc}
            alt={`Logotipo de ${branding.institutionName}`}
            className="h-full w-full object-contain"
          />
        ) : (
          <span className="text-xs font-semibold tracking-tight">
            {buildMonogram(branding.institutionName)}
          </span>
        )}
      </div>
      <p
        className={`min-w-0 font-semibold leading-tight tracking-tight text-primary ${
          compact ? 'truncate text-sm' : 'line-clamp-2 text-sm'
        }`}
      >
        {branding.institutionName}
      </p>
    </div>
  )
}

export function AppLayout() {
  const { user, logout } = useAuth()
  const navigate = useNavigate()
  const [menuOpen, setMenuOpen] = useState(false)
  const [signingOut, setSigningOut] = useState(false)
  const [branding, setBranding] = useState<InstitutionBranding>(DEFAULT_BRANDING)

  const userId = user?.id

  useEffect(() => {
    if (!userId) {
      return
    }

    const controller = new AbortController()
    fetchInstitutionBranding(controller.signal)
      .then((data) => {
        if (!controller.signal.aborted) {
          setBranding(data)
        }
      })
      .catch(() => {
        if (!controller.signal.aborted) {
          setBranding(DEFAULT_BRANDING)
        }
      })

    function handleBrandingUpdated(event: Event) {
      const detail = (event as CustomEvent<InstitutionBranding>).detail
      if (detail?.institutionName) {
        setBranding(detail)
      }
    }

    window.addEventListener(INSTITUTION_BRANDING_EVENT, handleBrandingUpdated)
    return () => {
      controller.abort()
      window.removeEventListener(INSTITUTION_BRANDING_EVENT, handleBrandingUpdated)
    }
  }, [userId])

  useEffect(() => {
    document.title = branding.institutionName
  }, [branding.institutionName])

  if (!user) {
    return null
  }

  const navItems = getNavItemsForRole(user.role)

  async function handleLogout() {
    setSigningOut(true)
    try {
      await logout()
      navigate('/login', { replace: true, state: null })
    } finally {
      setSigningOut(false)
    }
  }

  return (
    <div className="min-h-screen bg-background text-ink lg:flex">
      <header className="flex items-center justify-between gap-3 border-b border-border bg-surface px-4 py-3 lg:hidden print:hidden">
        <InstitutionBrand branding={branding} compact />
        <button
          type="button"
          onClick={() => setMenuOpen((open) => !open)}
          aria-expanded={menuOpen}
          aria-controls="primary-navigation"
          className="shrink-0 rounded-md border border-border px-3 py-1.5 text-sm font-medium text-primary hover:bg-background"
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
        <div className="hidden border-b border-border px-4 py-4 lg:block">
          <InstitutionBrand branding={branding} />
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
