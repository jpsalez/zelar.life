import { Link } from 'react-router'
import { getCurrentUser } from '../../api/session.ts'
import Logo from '../../components/Logo.tsx'
import styles from './LandingHeader.module.css'

export default function LandingHeader() {
  return (
    <header className={styles.header}>
      <a href="#top" aria-label="Zelar, voltar ao topo">
        <Logo onLight />
      </a>
      <nav aria-label="Principal" className={styles.nav}>
        <a href="#baixar" className={styles.link}>
          Download
        </a>
        <Link
          to={getCurrentUser() ? '/assistente' : '/entrar'}
          className={`${styles.link} ${styles.signIn}`}
        >
          Entrar
        </Link>
      </nav>
    </header>
  )
}
