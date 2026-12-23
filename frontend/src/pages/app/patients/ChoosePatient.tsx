import { Clock, Eye, UserPlus } from 'lucide-react'
import { Link, useNavigate } from 'react-router'
import { canAddPatient, type Patient, ROLE_LABELS } from '../../../api/care.ts'
import { formatDay } from '../patient/format.ts'
import { useAppContext } from '../useAppContext.ts'
import styles from './ChoosePatient.module.css'

// Quem atender ou olhar: no celular, é aqui que se troca de paciente e se
// começa o turno.
export default function ChoosePatient() {
  const {
    patients,
    patient: current,
    selectPatient,
    activeShift,
    startShiftFor,
    requestEndShift,
  } = useAppContext()
  const navigate = useNavigate()

  function see({ id }: Patient) {
    selectPatient(id)
    navigate('/tarefas')
  }

  function openFile({ id }: Patient) {
    selectPatient(id)
    navigate('/paciente')
  }

  function attend(patient: Patient) {
    startShiftFor(patient.id)
    see(patient)
  }

  return (
    <section className={styles.page} data-choose-patient>
      <h1>Escolher paciente</h1>
      <ul className={styles.list}>
        {patients.map((patient) => {
          const onShift = activeShift?.patientId === patient.id
          return (
            <li key={patient.id} className={styles.card}>
              <div className={styles.top}>
                <h2>{patient.name}</h2>
                <button
                  type="button"
                  className={styles.file}
                  aria-label={`Ver ficha de ${patient.name}`}
                  onClick={() => openFile(patient)}
                >
                  Ver ficha
                </button>
              </div>
              {patient.deleteAt && (
                <p className={styles.status}>
                  Será apagado em {formatDay(patient.deleteAt)}
                </p>
              )}
              <p className={styles.role}>
                Você é {ROLE_LABELS[patient.role].toLowerCase()}
              </p>
              {patient.id === current.id && (
                <p className={styles.status}>
                  <Eye size={18} aria-hidden />
                  Vendo agora
                </p>
              )}
              {onShift && (
                <p className={styles.status}>
                  <Clock size={18} aria-hidden />
                  Em turno desde {activeShift.startedAt}
                </p>
              )}
              {activeShift && !onShift && (
                <p className={styles.role}>
                  Encerre o turno atual para cuidar.
                </p>
              )}
              <div className={styles.actions}>
                {onShift ? (
                  <>
                    <button
                      type="button"
                      className="button"
                      onClick={() => see(patient)}
                    >
                      Continuar
                    </button>
                    <button
                      type="button"
                      className="button button-secondary"
                      onClick={requestEndShift}
                    >
                      Encerrar turno
                    </button>
                  </>
                ) : (
                  <>
                    {!activeShift && (
                      <button
                        type="button"
                        className="button"
                        onClick={() => attend(patient)}
                      >
                        Vou cuidar agora
                      </button>
                    )}
                    <button
                      type="button"
                      className={`link ${styles.file}`}
                      onClick={() => see(patient)}
                    >
                      Só olhar
                    </button>
                  </>
                )}
              </div>
            </li>
          )
        })}
      </ul>
      {canAddPatient(patients) && (
        <Link to="/pacientes/novo" className="button button-secondary">
          <UserPlus size={20} aria-hidden />
          Adicionar familiar
        </Link>
      )}
    </section>
  )
}
