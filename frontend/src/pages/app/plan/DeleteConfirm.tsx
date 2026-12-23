import type { PlanItemRef } from '../../../api/plan.ts'
import FormError from '../../../components/FormError.tsx'
import { useAction } from '../../../hooks/useAction.ts'
import styles from './DialogForm.module.css'

type DeleteConfirmProps = {
  kind: PlanItemRef['kind']
  onConfirm: () => Promise<void>
  onCancel: () => void
}

export default function DeleteConfirm({
  kind,
  onConfirm,
  onCancel,
}: DeleteConfirmProps) {
  const { run, error, pending } = useAction(onConfirm)

  return (
    <div className={styles.dialog}>
      <p className={styles.text}>
        Use só para cadastro errado.{' '}
        {kind === 'medication' ? 'O remédio some' : 'A rotina some'} do plano e
        das tarefas. Depois de 24 horas só é possível suspender.
      </p>
      <FormError message={error} />
      <div className={styles.actions}>
        <button
          type="button"
          className="button button-secondary"
          onClick={onCancel}
        >
          Cancelar
        </button>
        <button
          type="button"
          className="button"
          disabled={pending}
          onClick={run}
        >
          Excluir
        </button>
      </div>
    </div>
  )
}
