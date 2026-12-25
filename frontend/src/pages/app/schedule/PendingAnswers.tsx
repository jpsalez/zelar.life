import { useCallback } from 'react'
import { getInbox } from '../../../api/inbox.ts'
import type { Schedule } from '../../../api/schedule.ts'
import StatusMessage from '../../../components/StatusMessage.tsx'
import InboxList from '../inbox/InboxList.tsx'
import { openGroups } from '../inbox/items.ts'
import { useLoad } from '../patient/useLoad.ts'

type PendingAnswersProps = {
  schedule: Schedule | null // cada escala que chega busca de novo os avisos
  onChanged: () => void
}

// Os plantões a confirmar e os pedidos a aprovar, de todos os pacientes: os
// mesmos avisos da Caixa de entrada.
export default function PendingAnswers({
  schedule,
  onChanged,
}: PendingAnswersProps) {
  const load = useCallback(async () => {
    // Enquanto a escala carrega, fica o que já estava na tela.
    if (!schedule) return new Promise<never>(() => {})
    const items = openGroups(await getInbox('pending'))
    const answers = items.filter(({ actions }) =>
      actions.some(
        (action) => action === 'confirm_shift' || action === 'approve',
      ),
    )
    return { answers, schedule }
  }, [schedule])
  const { data, failed, reload } = useLoad(load)

  if (failed && !data) {
    return (
      <StatusMessage
        kind="error"
        message="Não foi possível carregar o que precisa de você."
        onRetry={reload}
      />
    )
  }

  return (
    <InboxList
      sections={
        data?.answers.length
          ? [{ title: 'Precisa de você', items: data.answers }]
          : []
      }
      onChanged={onChanged}
    />
  )
}
