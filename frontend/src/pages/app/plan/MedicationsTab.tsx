import { type Medication, planItemTitle } from '../../../api/plan.ts'
import PlanMessage from './PlanMessage.tsx'
import PlanRow from './PlanRow.tsx'
import PlanSection from './PlanSection.tsx'
import styles from './PlanPage.module.css'
import PrescriptionButton from './PrescriptionButton.tsx'
import { medicationRow } from './rowText.ts'

type MedicationsTabProps = {
  medications: Medication[]
  canEdit: boolean
  selectedId?: string
  onOpen: (medication: Medication) => void
  onAdd: () => void
  onPhoto?: (photo: File) => void // sem consentimento de IA não há foto
}

export default function MedicationsTab({
  medications,
  canEdit,
  selectedId,
  onOpen,
  onAdd,
  onPhoto,
}: MedicationsTabProps) {
  const noPhoto = (
    <p className={styles.note}>
      A foto da receita precisa do consentimento de IA, em Ficha, Privacidade e
      dados.
    </p>
  )

  if (medications.length === 0) {
    return canEdit ? (
      <PlanMessage
        title="Comece pelos remédios."
        text="O plano é a base de tudo: as tarefas, os avisos e as respostas do Assistente saem dele."
      >
        <button type="button" className="button" onClick={onAdd}>
          Adicionar remédio
        </button>
        {onPhoto ? (
          <PrescriptionButton
            className="button button-secondary"
            onFile={onPhoto}
          />
        ) : (
          noPhoto
        )}
      </PlanMessage>
    ) : (
      <PlanMessage title="O plano ainda não foi preenchido." />
    )
  }

  const active = medications
    .filter(({ status }) => status === 'active')
    .toSorted(
      (a, b) =>
        Number(a.schedule.kind === 'as_needed') -
        Number(b.schedule.kind === 'as_needed'),
    )
  const suspended = medications.filter(({ status }) => status === 'suspended')
  const row = (medication: Medication) => (
    <PlanRow
      key={medication.id}
      title={planItemTitle(medication)}
      lines={[
        medication.status === 'suspended'
          ? (medication.suspendedReason ?? 'Suspenso')
          : medicationRow(medication),
      ]}
      selected={medication.id === selectedId}
      onOpen={() => onOpen(medication)}
    />
  )

  return (
    <>
      <ul className={styles.list}>{active.map(row)}</ul>
      {suspended.length > 0 && (
        <PlanSection title="Suspensos" count={suspended.length} collapsible>
          {suspended.map(row)}
        </PlanSection>
      )}
      {canEdit && !onPhoto && noPhoto}
    </>
  )
}
