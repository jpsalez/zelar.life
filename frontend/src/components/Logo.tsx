import logo from '../assets/logo.webp'
import logoInk from '../assets/logo-ink.webp'
import styles from './Logo.module.css'

// As letras são claras; `onLight` troca pelas escuras.
export default function Logo({ onLight = false }: { onLight?: boolean }) {
  return (
    <img src={onLight ? logoInk : logo} alt="Zelar" className={styles.logo} />
  )
}
