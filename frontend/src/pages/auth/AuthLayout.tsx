import { ShieldCheck } from 'lucide-react'
import { Link, Outlet } from 'react-router'
import Logo from '../../components/Logo.tsx'
import loginPhoto from '../../assets/login-photo.jpg'
import styles from './AuthLayout.module.css'

export default function AuthLayout() {
  return (
    <div className={styles.page}>
      <aside className={styles.hero}>
        <img src={loginPhoto} alt="" className={styles.photo} />
        <div className={styles.veil} />
        <Link
          to="/"
          className={styles.wordmark}
          aria-label="Zelar, página inicial"
        >
          <Logo />
        </Link>
        <div className={styles.pitch}>
          <p className={styles.headline}>
            O cuidado de quem você ama, sempre bem informado
            <span className={styles.accent}>.</span>
          </p>
          <p className={styles.lead}>
            Remédios, rotinas e turnos registrados por voz. A família acompanha
            tudo, de onde estiver.
          </p>
        </div>
        <p className={styles.note}>
          <ShieldCheck size={28} aria-hidden className={styles.accent} />
          <span>
            <strong>Dados de saúde protegidos</strong>
            Em conformidade com a LGPD
          </span>
        </p>
      </aside>
      <main className={styles.main}>
        <div className={styles.panel}>
          <Outlet />
        </div>
      </main>
    </div>
  )
}
