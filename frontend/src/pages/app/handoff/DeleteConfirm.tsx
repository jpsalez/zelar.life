import FormError from '../../../components/FormError.tsx'
import { useAction } from '../../../hooks/useAction.ts'
import styles from './Audio.module.css'

type DeleteConfirmProps = {
  question: string
  action?: string
  onConfirm: () => Promise<unknown>
  onCancel: () => void
}

// "Excluir?" no próprio item, antes de apagar de vez.
export default function DeleteConfirm({
  question,
  action = 'Excluir',
  onConfirm,
  onCancel,
}: DeleteConfirmProps) {
  const remove = useAction(async () => {
    await onConfirm()
  })

  return (
    <>
      <div className={styles.row}>
        <p>{question}</p>
        <button
          type="button"
          className="text-action"
          disabled={remove.pending}
          onClick={remove.run}
        >
          {action}
        </button>
        <button type="button" className="text-action" onClick={onCancel}>
          Voltar
        </button>
      </div>
      <FormError message={remove.error} />
    </>
  )
}
