import { Link, useLocation } from 'react-router'
import { SCREENS } from './navigation.ts'

// Lugar das telas que ainda serão construídas, para o menu já funcionar.
export default function ComingSoon() {
  const { pathname } = useLocation()
  const screen = Object.values(SCREENS).find(({ to }) => to === pathname)

  return (
    <section style={{ padding: '2rem 1.25rem', display: 'grid', gap: '1rem' }}>
      <h1>{screen?.label}</h1>
      <p style={{ color: 'var(--ink-soft)' }}>
        Esta tela ainda vai ser construída.
      </p>
      <Link to="/" className="link">
        Voltar para o Assistente
      </Link>
    </section>
  )
}
