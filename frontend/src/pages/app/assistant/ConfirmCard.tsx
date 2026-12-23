import { useState } from 'react'
import { confirmChange, type PlanChange } from '../../../api/assistant.ts'
import { useAppContext } from '../useAppContext.ts'
import styles from './Assistant.module.css'
import Outcome from './Outcome.tsx'

type ConfirmCardProps = {
  messageId: string
  change: PlanChange
  resolved?: string
  onResolve: (value: 'confirmed' | 'cancelled') => void
}

// Nada é salvo antes do toque em Confirmar.
export default function ConfirmCard({
  messageId,
  change,
  resolved,
  onResolve,
}: ConfirmCardProps) {
  const { patient } = useAppContext()
  const [saving, setSaving] = useState(false)

  async function confirm() {
    setSaving(true)
    await confirmChange(patient.id, messageId)
    onResolve('confirmed')
  }

  if (resolved) {
    return (
      <Outcome>
        {resolved === 'confirmed'
          ? 'Alteração salva no plano.'
          : 'Alteração cancelada.'}
      </Outcome>
    )
  }

  return (
    <section className={styles.card} aria-labelledby={`${messageId}-title`}>
      <h2 id={`${messageId}-title`}>Confirmar alteração</h2>
      <div className={styles.diff}>
        <p>
          <span className="label">Antes</span>
          {change.title}
          <small>{change.before}</small>
        </p>
        <p>
          <span className="label">Depois</span>
          {change.title}
          <small>{change.after}</small>
        </p>
      </div>
      <div className={styles.actions}>
        <button
          type="button"
          className="button"
          disabled={saving}
          onClick={confirm}
        >
          Confirmar
        </button>
        <button
          type="button"
          className={'button button-secondary'}
          disabled={saving}
          onClick={() => onResolve('cancelled')}
        >
          Cancelar
        </button>
      </div>
    </section>
  )
}
