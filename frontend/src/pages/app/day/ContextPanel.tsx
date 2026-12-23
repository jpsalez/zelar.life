import type { Task } from '../../../api/records.ts'
import EmergencyButton from '../emergency/EmergencyButton.tsx'
import PatientSwitcher from '../PatientSwitcher.tsx'
import { useAppContext } from '../useAppContext.ts'
import CaringNow from './CaringNow.tsx'
import styles from './ContextPanel.module.css'
import DayAlerts from './DayAlerts.tsx'
import NextTask from './NextTask.tsx'

type ContextPanelProps = {
  locked: boolean
  onDone: (task: Task) => void
  onSkip: (task: Task) => void
}

// Computador: painel à direita com o paciente, a próxima tarefa, quem cuida
// agora e os alertas. Celular: só os alertas no alto e a próxima tarefa fixa
// embaixo (o paciente fica na barra do topo).
export default function ContextPanel({
  locked,
  onDone,
  onSkip,
}: ContextPanelProps) {
  const { patients, patient, selectPatient, todayTasks, callEmergency } =
    useAppContext()

  return (
    <aside className={styles.context} aria-label="Contexto do paciente">
      <div className={styles.patient}>
        <EmergencyButton className={styles.emergency} onClick={callEmergency} />
        <PatientSwitcher
          patients={patients}
          current={patient}
          onSelect={selectPatient}
          variant="heading"
        />
      </div>
      <NextTask
        tasks={todayTasks}
        locked={locked}
        onDone={onDone}
        onSkip={onSkip}
      />
      <CaringNow />
      <DayAlerts tasks={todayTasks} />
    </aside>
  )
}
