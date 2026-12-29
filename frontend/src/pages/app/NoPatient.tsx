import type { ReactNode } from 'react'
import { Link } from 'react-router'
import styles from './NoPatient.module.css'

type NoPatientProps = {
  children: ReactNode // o cadastro, quando aberto
  onSignOut: () => void
}

// Quem não está em nenhum cuidado: sem menu nem barras, só o que dá para fazer.
export default function NoPatient({ children, onSignOut }: NoPatientProps) {
  return (
    <main className={styles.page}>
      {children || (
        <>
          <h1>Você não cuida de ninguém agora</h1>
          <p>Adicione um paciente ou peça um convite a quem organiza.</p>
          <Link to="/pacientes/novo" className="button">
            Adicionar paciente
          </Link>
          <button type="button" className={styles.signOut} onClick={onSignOut}>
            Sair da conta
          </button>
        </>
      )}
    </main>
  )
}
