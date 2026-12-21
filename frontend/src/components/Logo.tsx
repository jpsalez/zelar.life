import styles from './Logo.module.css'
import LogoMark from './LogoMark.tsx'

export default function Logo() {
  return (
    <span className={styles.logo}>
      <LogoMark className={styles.mark} />
      Zelar
    </span>
  )
}
