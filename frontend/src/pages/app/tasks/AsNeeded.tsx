import type { Task } from '../../../api/records.ts'
import { asNeededWarning } from '../records/recordData.ts'
import ActionCard from './ActionCard.tsx'

type AsNeededProps = {
  tasks: Task[]
  disabled: boolean
  onGive: (task: Task) => void
}

// Os remédios "se necessário", com o quanto já foi usado.
export default function AsNeeded({ tasks, disabled, onGive }: AsNeededProps) {
  return tasks.map((task) => {
    const { asNeeded } = task
    if (!asNeeded) return null
    const warning = asNeededWarning(task)
    return (
      <ActionCard
        key={task.id}
        title={task.title}
        detail={`Se necessário, ${asNeeded.takenLast24h} de ${asNeeded.maxPerDay} em 24 h`}
        warning={warning}
        action={warning ? 'Já foi dada' : 'Dar agora'}
        disabled={disabled}
        onAction={() => onGive(task)}
      />
    )
  })
}
