import logo from '../assets/logo.webp'
import styles from './Logo.module.css'

// As letras são claras: só para fundo escuro.
export default function Logo() {
  return <img src={logo} alt="Zelar" className={styles.logo} />
}
