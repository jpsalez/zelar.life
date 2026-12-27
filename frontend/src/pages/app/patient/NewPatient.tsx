import { useState } from 'react'
import { Link, useLocation, useNavigate, useOutletContext } from 'react-router'
import { canAddPatient } from '../../../api/care.ts'
import { createPatient } from '../../../api/patient.ts'
import type { NewPatientContext } from '../useAppContext.ts'
import ConsentForm from './ConsentForm.tsx'
import EditForm from './EditForm.tsx'
import styles from './Patient.module.css'
import { newPatientFields, newPatientFrom } from './profileFields.ts'

const STEPS = ['Dados', 'Consentimento', 'Plano']

// Cadastro em três passos; nada é gravado antes do consentimento.
export default function NewPatient() {
  const { patients, selectPatient, user } =
    useOutletContext<NewPatientContext>()
  const navigate = useNavigate()
  const [identity, setIdentity] = useState<ReturnType<typeof newPatientFrom>>()
  // O recém-cadastrado vai no histórico: a troca de paciente remonta a tela.
  const { state } = useLocation()
  const created = patients.find(({ id }) => id === state?.createdId)
  const step = created ? 2 : identity ? 1 : 0
  if (!created && !canAddPatient(patients)) {
    return (
      <div className={styles.page}>
        <p className={styles.soft}>
          Só quem organiza o cuidado cadastra um paciente.
        </p>
      </div>
    )
  }

  return (
    // `data-choose-patient`: esconde o nome do paciente atual na barra.
    <div className={`${styles.page} ${styles.centered}`} data-choose-patient>
      <h1 className={styles.heading}>Adicionar familiar</h1>
      <div className={styles.narrow}>
        <ol className={styles.steps}>
          {STEPS.map((label, index) => (
            <li key={label} aria-current={index === step ? 'step' : undefined}>
              {index + 1} {label}
            </li>
          ))}
        </ol>

        {step === 0 && (
          <>
            <EditForm
              fields={newPatientFields()}
              submitLabel="Continuar"
              onSubmit={async (values) => setIdentity(newPatientFrom(values))}
            />
            <Link to="/pacientes" className="text-action">
              Cancelar
            </Link>
          </>
        )}

        {step === 1 && identity && (
          <>
            <ConsentForm
              patientName={identity.nickname}
              userName={user.name}
              onSubmit={async (consent) => {
                const { id } = await createPatient(identity, consent)
                selectPatient(id)
                navigate('.', { replace: true, state: { createdId: id } })
              }}
            />
            <Link to="/pacientes" className="text-action">
              Cancelar
            </Link>
          </>
        )}

        {created && (
          <div className={styles.detail}>
            <p>{created.name} já está na sua lista. Agora monte o plano.</p>
            <button
              type="button"
              className="button"
              onClick={() => navigate('/plano')}
            >
              Montar o plano de cuidados
            </button>
            <button
              type="button"
              className="button button-secondary"
              onClick={() => navigate('/familia')}
            >
              Convidar quem ajuda
            </button>
          </div>
        )}
      </div>
    </div>
  )
}
