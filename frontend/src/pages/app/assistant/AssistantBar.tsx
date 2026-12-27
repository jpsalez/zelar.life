import { useAppContext } from '../useAppContext.ts'
import styles from './AssistantBar.module.css'
import Composer from './Composer.tsx'

// Celular e tablet: o campo do assistente acima da barra de baixo. Falar ou
// enviar abre o painel na própria tela.
export default function AssistantBar({ onAdd }: { onAdd?: () => void }) {
  const { patient, openTalk } = useAppContext()
  if (patient.assistantOff) return null

  return (
    <div className={styles.bar}>
      <Composer onAdd={onAdd} onMic={() => openTalk()} onSend={openTalk} />
    </div>
  )
}
