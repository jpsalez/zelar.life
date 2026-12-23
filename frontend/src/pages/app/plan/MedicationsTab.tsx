import { type Medication, planItemTitle } from '../../../api/plan.ts'
import { medicationRowLines } from '../../../utils/planText.ts'
import PlanMessage from './PlanMessage.tsx'
import PlanRow from './PlanRow.tsx'
import PlanSection from './PlanSection.tsx'
import PrescriptionButton from './PrescriptionButton.tsx'
import PrescriptionCard from './PrescriptionCard.tsx'

type MedicationsTabProps = {
  medications: Medication[]
  canEdit: boolean
  onOpen: (medication: Medication) => void
  onAdd: () => void
  onPhoto?: (photo: File) => void // sem consentimento de IA não há foto
}

export default function MedicationsTab({
  medications,
  canEdit,
  onOpen,
  onAdd,
  onPhoto,
}: MedicationsTabProps) {
  const noPhoto =
    'A foto da receita precisa do consentimento de IA, em Ficha, Privacidade e dados.'

  if (medications.length === 0) {
    return canEdit ? (
      <PlanMessage
        title="Comece pelas medicações."
        text="O plano é a base de tudo: as tarefas, os avisos e as respostas do Assistente saem dele."
      >
        <button type="button" className="button" onClick={onAdd}>
          Adicionar medicação
        </button>
        {onPhoto ? (
          <PrescriptionButton
            className="button button-secondary"
            onFile={onPhoto}
          />
        ) : (
          <p>{noPhoto}</p>
        )}
      </PlanMessage>
    ) : (
      <PlanMessage title="O plano ainda não foi preenchido." />
    )
  }

  const active = medications.filter(({ status }) => status === 'active')
  const asNeeded = active.filter(
    ({ schedule }) => schedule.kind === 'as_needed',
  )
  const scheduled = active.filter(
    ({ schedule }) => schedule.kind !== 'as_needed',
  )
  const suspended = medications.filter(({ status }) => status === 'suspended')

  const section = (title: string, items: Medication[], collapsible = false) =>
    items.length > 0 && (
      <PlanSection title={title} count={items.length} collapsible={collapsible}>
        {items.map((medication) => (
          <PlanRow
            key={medication.id}
            title={planItemTitle(medication)}
            lines={
              medication.status === 'suspended'
                ? [medication.suspendedReason ?? 'Suspensa']
                : medicationRowLines(medication)
            }
            onOpen={() => onOpen(medication)}
          />
        ))}
      </PlanSection>
    )

  return (
    <>
      {section('Ativas', scheduled)}
      {section('Se necessário', asNeeded)}
      {section('Suspensas', suspended, true)}
      {canEdit &&
        (onPhoto ? <PrescriptionCard onFile={onPhoto} /> : <p>{noPhoto}</p>)}
    </>
  )
}
