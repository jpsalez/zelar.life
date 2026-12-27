import { TriangleAlert } from 'lucide-react'
import { Link } from 'react-router'
import type { Role } from '../../../api/care.ts'
import { getTasks, type Task } from '../../../api/records.ts'
import { SCREENS } from '../navigation.ts'
import { useDayQuery } from '../tasks/useDayQuery.ts'
import { useAppContext } from '../useAppContext.ts'
import styles from './Assistant.module.css'

const AROUND = [
  'Como foi o dia?',
  'O que aconteceu ontem?',
  'O que falta hoje?',
]

// O cuidador pode começar registrando um remédio que o paciente tem hoje.
function suggestionsFor(role: Role, tasks: Task[]) {
  if (role !== 'caregiver') return AROUND
  const dose = tasks.find(
    ({ kind, record }) => kind === 'medication' && !record,
  )
  return [
    'O que falta no turno?',
    dose ? `Já dei ${dose.title}` : 'Como foi o dia?',
    'O que aconteceu ontem?',
  ]
}

type SuggestionsProps = { onChoose: (text: string) => void }

// Para começar a conversa: o que está atrasado e perguntas prontas.
export default function Suggestions({ onChoose }: SuggestionsProps) {
  const { patient, today, revision } = useAppContext()
  const { data: tasks } = useDayQuery(getTasks, patient.id, today, revision)
  const late = tasks?.filter(({ status }) => status === 'late').length ?? 0

  return (
    <div className={styles.suggestions}>
      {late > 0 && (
        <Link to={SCREENS.tasks.to} className={styles.chip}>
          <TriangleAlert size={18} className={styles.warning} aria-hidden />
          {late === 1 ? '1 tarefa atrasada' : `${late} tarefas atrasadas`}
        </Link>
      )}
      {suggestionsFor(patient.role, tasks ?? []).map((suggestion) => (
        <button
          key={suggestion}
          type="button"
          className={styles.chip}
          onClick={() => onChoose(suggestion)}
        >
          {suggestion}
        </button>
      ))}
    </div>
  )
}
