import { type Routine, planItemTitle } from '../../../api/plan.ts'
import { ROUTINE_GROUPS, routineRowLines } from '../../../utils/planText.ts'
import PlanMessage from './PlanMessage.tsx'
import PlanRow from './PlanRow.tsx'
import PlanSection from './PlanSection.tsx'

type RoutinesTabProps = {
  routines: Routine[]
  onOpen: (routine: Routine) => void
}

const clock = ({ timing }: Routine) =>
  timing.kind === 'fixed' ? timing.time : timing.from

// Os grupos seguem a ordem do mais cedo no dia.
function groupRoutines(routines: Routine[]) {
  const groups = new Map<string, Routine[]>()
  for (const routine of routines.toSorted((a, b) =>
    clock(a).localeCompare(clock(b)),
  )) {
    const title = ROUTINE_GROUPS[routine.type]
    groups.set(title, [...(groups.get(title) ?? []), routine])
  }
  return [...groups]
}

export default function RoutinesTab({ routines, onOpen }: RoutinesTabProps) {
  if (routines.length === 0) {
    return <PlanMessage title="Nenhuma rotina ainda." />
  }

  const active = routines.filter(({ status }) => status === 'active')
  const suspended = routines.filter(({ status }) => status === 'suspended')
  const row = (routine: Routine) => (
    <PlanRow
      key={routine.id}
      title={planItemTitle(routine)}
      lines={
        routine.status === 'suspended'
          ? [routine.suspendedReason ?? 'Suspensa']
          : routineRowLines(routine)
      }
      onOpen={() => onOpen(routine)}
    />
  )

  return (
    <>
      {groupRoutines(active).map(([title, items]) => (
        <PlanSection key={title} title={title} count={items.length}>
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
