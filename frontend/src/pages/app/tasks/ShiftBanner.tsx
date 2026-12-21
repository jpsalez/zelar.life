import { useAppContext } from '../useAppContext.ts'
import styles from './ShiftBanner.module.css'

export default function ShiftBanner() {
  const { shift } = useAppContext()
  if (shift) return null

  return <p className={styles.banner}>Inicie o turno para registrar.</p>
}
