import { useState } from 'react'
import { useNavigate, useParams } from 'react-router'
import { undoPatientDeletion } from '../../../api/patient.ts'
import { useAction } from '../../../hooks/useAction.ts'
import FormError from '../../../components/FormError.tsx'
import PlanActions from '../plan/PlanActions.tsx'
import PlanHeader from '../plan/PlanHeader.tsx'
import { useAppContext } from '../useAppContext.ts'
import DataTab from './DataTab.tsx'
import { formatDay } from './format.ts'
import styles from './Patient.module.css'
import PatientFile from './PatientFile.tsx'
import PeopleTab from './PeopleTab.tsx'

type Tab = 'ficha' | 'pessoas' | 'dados'

const TABS: { value: Tab; label: string }[] = [
  { value: 'ficha', label: 'Ficha' },
  { value: 'pessoas', label: 'Pessoas' },
  { value: 'dados', label: 'Dados' },
]

export default function PatientPage() {
  const { patient } = useAppContext()
  const { tab: wanted } = useParams()
  const navigate = useNavigate()
  const canEdit = patient.role === 'responsible'
  const tabs = TABS.filter(({ value }) => canEdit || value !== 'dados')
  const tab = tabs.find(({ value }) => value === wanted)?.value ?? 'ficha'
  const [inviting, setInviting] = useState(false)
  const undo = useAction(() => undoPatientDeletion(patient.id))
  const inviteLabel =
    canEdit && tab === 'pessoas' ? 'Convidar pessoa' : undefined

  return (
    <div className={styles.page} data-patient>
      <PlanHeader
        title="Ficha e família"
        tabs={tabs}
        tab={tab}
        onTab={(next) =>
          navigate(next === 'ficha' ? '/paciente' : `/paciente/${next}`, {
            replace: true,
          })
        }
        addLabel={inviteLabel}
        onAdd={() => setInviting(true)}
        tabRef={null}
      />
      {patient.deleteAt && (
        <div className={styles.banner} role="status">
          <p>
            {patient.name} será apagado em {formatDay(patient.deleteAt)}.
          </p>
          {canEdit && (
            <button
              type="button"
              className="button button-secondary"
              disabled={undo.pending}
              onClick={undo.run}
            >
              Desfazer
            </button>
          )}
          <FormError message={undo.error} />
        </div>
      )}
      {tab === 'ficha' && <PatientFile />}
      {tab === 'pessoas' && (
        <PeopleTab
          inviting={inviting}
          onCloseInvite={() => setInviting(false)}
        />
      )}
      {tab === 'dados' && <DataTab />}
      {inviteLabel && (
        <PlanActions addLabel={inviteLabel} onAdd={() => setInviting(true)} />
      )}
    </div>
  )
}
