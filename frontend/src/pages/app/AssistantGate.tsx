import { Link } from 'react-router'
import Assistant from './assistant/Assistant.tsx'
import styles from './NoPatient.module.css'
import { useAppContext } from './useAppContext.ts'

// Sem o consentimento de IA o assistente nem abre (spec 09).
export default function AssistantGate() {
  const { patient } = useAppContext()
  if (!patient.assistantOff) return <Assistant />

  const canTurnOn = patient.role === 'responsible'

  return (
    <section className={styles.off}>
      <h1>Assistente desligado</h1>
      <p>
        O assistente com IA está desligado para {patient.name}. O resto do app
        funciona normalmente.
      </p>
      {!canTurnOn && <p>Só quem organiza o cuidado pode ligar.</p>}
      <Link to={canTurnOn ? '/ficha/dados' : '/tarefas'} className="button">
        {canTurnOn ? 'Ligar o assistente' : 'Ver as tarefas'}
      </Link>
    </section>
  )
}
