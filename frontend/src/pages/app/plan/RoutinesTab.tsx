import { type Routine, planItemTitle } from '../../../api/plan.ts'
import { ROUTINE_GROUPS } from '../../../utils/planText.ts'
import PlanMessage from './PlanMessage.tsx'
import PlanRow from './PlanRow.tsx'
import PlanSection from './PlanSection.tsx'
import { byClock } from './planView.ts'
import { routineRow } from './rowText.ts'

type RoutinesTabProps = {
  routines: Routine[]
  selectedId?: string
  onOpen: (routine: Routine) => void
}

// Os grupos seguem a ordem do mais cedo no dia.
function groupRoutines(routines: Routine[]) {
  const groups = new Map<string, Routine[]>()
  for (const routine of routines.toSorted(byClock)) {
    const title = ROUTINE_GROUPS[routine.type]
    groups.set(title, [...(groups.get(title) ?? []), routine])
  }
  return [...groups]
}

export default function RoutinesTab({
  routines,
  selectedId,
  onOpen,
}: RoutinesTabProps) {
  if (routines.length === 0) {
    return <PlanMessage title="Nenhuma rotina ainda." />
  }

  const active = routines.filter(({ status }) => status === 'active')
  const suspended = routines.filter(({ status }) => status === 'suspended')
  const row = (routine: Routine) => (
    <PlanRow
      key={routine.id}
      title={planItemTitle(routine)}
      lines={[
        routine.status === 'suspended'
          ? (routine.suspendedReason ?? 'Suspensa')
          : routineRow(routine),
      ]}
      selected={routine.id === selectedId}
      onOpen={() => onOpen(routine)}
    />
  )

  return (
    <>
      {groupRoutines(active).map(([title, items]) => (
        <PlanSection key={title} title={title}>
          {items.map(row)}
        </PlanSection>
      ))}
      {suspended.length > 0 && (
        <PlanSection title="Suspensas" count={suspended.length} collapsible>
          {suspended.map(row)}
        </PlanSection>
      )}
    </>
  )
}
