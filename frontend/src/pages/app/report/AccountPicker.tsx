import { useCallback, useState } from 'react'
import { listSelectableAccounts } from '../../../api/reports.ts'
import FormError from '../../../components/FormError.tsx'
import StatusMessage from '../../../components/StatusMessage.tsx'
import { useFormSubmit } from '../../../hooks/useFormSubmit.ts'
import CheckRow from '../patient/CheckRow.tsx'
import { useLoad } from '../patient/useLoad.ts'
import { formatWhen } from './labels.ts'
import styles from './Report.module.css'

type AccountPickerProps = {
  reportId: string
  marked: string[]
  onSubmit: (ids: string[]) => Promise<void>
}

export default function AccountPicker({
  reportId,
  marked,
  onSubmit,
}: AccountPickerProps) {
  const load = useCallback(() => listSelectableAccounts(reportId), [reportId])
  const { data, failed, reload } = useLoad(load)
  const [ids, setIds] = useState(marked)
  const { handleSubmit, error, pending } = useFormSubmit(() => onSubmit(ids))

  if (failed) {
    return (
      <StatusMessage
        kind="error"
        message="Não deu para carregar."
        onRetry={reload}
      />
    )
  }
  if (!data) return <StatusMessage kind="loading" message="Carregando…" />
  if (data.length === 0) {
    return <StatusMessage kind="empty" message="Nada anotado." />
  }

  return (
    <form className={styles.sheet} onSubmit={handleSubmit}>
      {data.map((account) => (
        <CheckRow
          key={account.id}
          title={`${account.author}, ${formatWhen(account.at)}`}
          text={account.text}
          checked={ids.includes(account.id)}
          onChange={(checked) =>
            setIds(
              checked
                ? [...ids, account.id]
                : ids.filter((id) => id !== account.id),
            )
          }
        />
      ))}
      <FormError message={error} />
      <button type="submit" className="button" disabled={pending}>
        Salvar
      </button>
    </form>
  )
}
