import { Lock } from 'lucide-react'
import { useState } from 'react'
import { suggestToResponsible } from '../../../api/assistant.ts'
import { useAppContext } from '../useAppContext.ts'
import styles from './Assistant.module.css'
import Outcome from './Outcome.tsx'

type NoPermissionCardProps = {
  suggestion: string
  resolved?: string
  onResolve: (value: 'asking' | 'sent' | '') => void
}

// Antes de enviar a sugestão ao responsável, pede permissão.
export default function NoPermissionCard({
  suggestion,
  resolved,
  onResolve,
}: NoPermissionCardProps) {
  const { patient } = useAppContext()
  const [sending, setSending] = useState(false)

  async function send() {
    setSending(true)
    await suggestToResponsible(patient.id, suggestion)
    onResolve('sent')
  }

  if (resolved === 'sent') {
    return <Outcome>Enviei ao responsável.</Outcome>
  }

  if (resolved === 'asking') {
    return (
      <section className={styles.card}>
        <h2>Posso enviar sua pergunta ao responsável?</h2>
        <p className={styles.quote}>{suggestion}</p>
        <div className={styles.actions}>
          <button
            type="button"
            className="button"
            disabled={sending}
            onClick={send}
          >
            Enviar
          </button>
          <button
            type="button"
            className={'button button-secondary'}
            disabled={sending}
            onClick={() => onResolve('')}
          >
            Agora não
          </button>
        </div>
      </section>
    )
  }

  return (
    <section className={styles.card}>
      <h2 className={styles.withIcon}>
        <Lock size={18} aria-hidden />
        Só o familiar responsável pode fazer essa alteração.
      </h2>
      <div className={styles.actions}>
        <button
          type="button"
          className={'button button-secondary'}
          onClick={() => onResolve('asking')}
        >
          Sugerir ao responsável
        </button>
      </div>
    </section>
  )
}
