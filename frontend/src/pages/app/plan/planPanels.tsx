import type { ReactNode } from 'react'
import {
  isMedication,
  type Medication,
  planItemRef,
  planItemTitle,
  type Routine,
} from '../../../api/plan.ts'
import CareNoteForm from './CareNoteForm.tsx'
import DeleteConfirm from './DeleteConfirm.tsx'
import ItemDetail from './ItemDetail.tsx'
import MedicationForm from './MedicationForm.tsx'
import type { PlanHandlers, View } from './planView.ts'
import PrescriptionStatus from './PrescriptionStatus.tsx'
import RoutineForm from './RoutineForm.tsx'
import SuspendForm from './SuspendForm.tsx'

type Panel = {
  title: string
  size: 'drawer' | 'form' | 'dialog'
  body: ReactNode
}
type Context = PlanHandlers & { canEdit: boolean }
type Item = Medication | Routine

function detailPanel(item: Item, context: Context): Panel {
  const { canEdit, onView, onReactivate } = context
  return {
    title: planItemTitle(item),
    size: 'drawer',
    body: (
      <ItemDetail
        item={item}
        canEdit={canEdit}
        onEdit={() =>
          onView(
            isMedication(item)
              ? { kind: 'medication', medication: item }
              : { kind: 'routine', routine: item },
          )
        }
        onSuspend={() => onView({ kind: 'suspend', item })}
        onDelete={() => onView({ kind: 'delete', item })}
        onReactivate={() => onReactivate(planItemRef(item))}
      />
    ),
  }
}

function medicationPanel(
  { medication, prescription }: Extract<View, { kind: 'medication' }>,
  { onSaveMedication }: Context,
): Panel {
  const index = prescription?.index ?? 0
  return {
    title: medication ? `Editar ${medication.name}` : 'Novo remédio',
    size: 'form',
    body: (
      <MedicationForm
        key={`${medication?.id}-${medication?.version}-${index}`}
        medication={medication}
        prefill={prescription?.items[index]}
        receipt={prescription && { index, total: prescription.items.length }}
        onSubmit={onSaveMedication}
      />
    ),
  }
}

function routinePanel(routine: Routine | undefined, context: Context): Panel {
  return {
    title: routine ? `Editar ${routine.name}` : 'Nova rotina',
    size: 'form',
    body: (
      <RoutineForm
        key={`${routine?.id}-${routine?.version}`}
        routine={routine}
        onSubmit={context.onSaveRoutine}
      />
    ),
  }
}

function suspendPanel(item: Item, context: Context): Panel {
  const { onView, onSuspend } = context
  return {
    title: `Suspender ${item.name}`,
    size: 'dialog',
    body: (
      <SuspendForm
        kind={planItemRef(item).kind}
        onSubmit={(reason, effective) =>
          onSuspend(planItemRef(item), reason, effective)
        }
        onCancel={() => onView({ kind: 'detail', item })}
      />
    ),
  }
}

function deletePanel(item: Item, context: Context): Panel {
  const { onView, onDelete } = context
  return {
    title: `Excluir ${item.name}?`,
    size: 'dialog',
    body: (
      <DeleteConfirm
        kind={planItemRef(item).kind}
        onConfirm={() => onDelete(planItemRef(item))}
        onCancel={() => onView({ kind: 'detail', item })}
      />
    ),
  }
}

// O título, o tamanho e o conteúdo do painel para cada vista.
export function panelFor(view: View, context: Context): Panel {
  switch (view.kind) {
    case 'detail':
      return detailPanel(view.item, context)
    case 'medication':
      return medicationPanel(view, context)
    case 'routine':
      return routinePanel(view.routine, context)
    case 'care-note':
      return {
        title: view.note ? 'Editar cuidado' : 'Novo cuidado',
        size: 'form',
        body: (
          <CareNoteForm
            key={`${view.note?.id}-${view.note?.version}`}
            note={view.note}
            onSave={(input) => context.onSaveNote(input, view.note)}
            onDelete={context.onDeleteNote}
          />
        ),
      }
    case 'suspend':
      return suspendPanel(view.item, context)
    case 'delete':
      return deletePanel(view.item, context)
    case 'reading':
      return {
        title: 'Lendo a receita...',
        size: 'dialog',
        body: <PrescriptionStatus state="reading" onCancel={context.onClose} />,
      }
    case 'unreadable':
      return {
        title: 'Não consegui ler',
        size: 'dialog',
        body: (
          <PrescriptionStatus
            state="unreadable"
            message={view.message}
            onFile={context.onPhoto}
            onManual={() => context.onView({ kind: 'medication' })}
          />
        ),
      }
  }
}
