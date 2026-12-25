import { useCallback } from 'react'
import { Link, useLocation } from 'react-router'
import { getHandoffToReceive } from '../../api/handoff.ts'
import styles from './ReadHandoffBanner.module.css'
import { useLoad } from './patient/useLoad.ts'

// Enquanto a passagem não é lida, as outras telas lembram. Não bloqueia nada.
export default function ReadHandoffBanner({
  patientId,
}: {
  patientId: string
}) {
  const { pathname } = useLocation()
  // Confere de novo a cada troca de tela.
  const load = useCallback(async () => {
    const handoff =
      pathname === '/passagem-de-turno'
        ? null
        : await getHandoffToReceive(patientId)
    return { unread: handoff !== null && !handoff.readAt }
  }, [patientId, pathname])
  const { data } = useLoad(load)

  if (!data?.unread || pathname === '/passagem-de-turno') return null

  return (
    <p role="status" className={styles.banner}>
      Leia a passagem.
      <Link to="/passagem-de-turno" className="link">
        Abrir
      </Link>
    </p>
  )
}
