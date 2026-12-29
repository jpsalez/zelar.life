import Logo from '../../components/Logo.tsx'
import landing from './Landing.module.css'
import styles from './LandingFooter.module.css'

export default function LandingFooter() {
  return (
    <footer className={landing.dark}>
      <div className={`${landing.wrap} ${styles.footer}`}>
        <a href="#top" aria-label="Zelar, voltar ao topo">
          <Logo />
        </a>
        <p>
          O Zelar organiza o cuidado e não substitui o médico. Em emergência,
          ligue 192.
        </p>
      </div>
    </footer>
  )
}
