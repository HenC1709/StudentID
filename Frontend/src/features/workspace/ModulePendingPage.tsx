import { useParams } from 'react-router'

interface ModulePendingPageProps {
  title: string
  sprint: string
  description: string
}

export function ModulePendingPage({ title, sprint, description }: ModulePendingPageProps) {
  const { verificationToken } = useParams()

  return (
    <section className="max-w-2xl space-y-3">
      <p className="text-xs font-medium tracking-wider text-accent uppercase">{sprint}</p>
      <h1 className="text-2xl font-semibold tracking-tight text-primary">{title}</h1>
      <p className="text-sm text-muted">{description}</p>
      {verificationToken && (
        <p className="rounded-md border border-border bg-surface px-4 py-3 text-xs text-muted">
          Ruta de verificación autenticada activa. La consulta al servicio de verificación se
          implementará en el Sprint 5.
        </p>
      )}
    </section>
  )
}
