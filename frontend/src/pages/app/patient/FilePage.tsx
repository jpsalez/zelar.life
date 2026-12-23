import { Phone, TriangleAlert } from 'lucide-react'
import { useCallback, useEffect, useState } from 'react'
import { Link } from 'react-router'
import { formatAddress, getProfile, saveProfile } from '../../../api/patient.ts'
import {
  type Contact,
  deleteContact,
  getPlan,
  saveContact,
} from '../../../api/plan.ts'
import Sheet from '../../../components/Sheet.tsx'
import StatusMessage from '../../../components/StatusMessage.tsx'
import { parseISODate } from '../../../utils/date.ts'
import PlanSection from '../plan/PlanSection.tsx'
import { useAppContext } from '../useAppContext.ts'
import ContactForm from './ContactForm.tsx'
import EditForm from './EditForm.tsx'
import PageHead from './PageHead.tsx'
import { telHref } from './format.ts'
import styles from './Patient.module.css'
import { BLOCKS, type Block } from './profileFields.ts'
import { useLoad } from './useLoad.ts'

type Editing =
  { kind: 'block'; block: Block } | { kind: 'contact'; contact?: Contact }

const SAVED_MS = 5000

function ageFrom(birthDate: string) {
  const birth = parseISODate(birthDate)
  const today = new Date()
  const age = today.getFullYear() - birth.getFullYear()
  const birthdayAhead =
    today < new Date(today.getFullYear(), birth.getMonth(), birth.getDate())
  return birthdayAhead ? age - 1 : age
}

export default function FilePage() {
  const { patient } = useAppContext()
  const canEdit = patient.role === 'responsible'
  const load = useCallback(
    () =>
      Promise.all([getProfile(patient.id), getPlan(patient.id)]).then(
        ([profile, plan]) => ({ profile, plan }),
      ),
    [patient.id],
  )
  const { data, failed, reload } = useLoad(load)
  const [editing, setEditing] = useState<Editing | null>(null)
  const [saved, setSaved] = useState(false)

  useEffect(() => {
    if (!saved) return
    const timer = setTimeout(() => setSaved(false), SAVED_MS)
    return () => clearTimeout(timer)
  }, [saved])

  if (failed || !data) {
    return (
      <div className={styles.page}>
        <PageHead title="Ficha" />
        {failed ? (
          <StatusMessage
            kind="error"
            message="Não deu para carregar a ficha."
            onRetry={reload}
          />
        ) : (
          <StatusMessage kind="loading" message="Carregando a ficha…" />
        )}
      </div>
    )
  }

  const { profile, plan } = data
  const { address, healthPlan, routine } = profile
  const medicines = plan.medications
    .filter(({ status }) => status === 'active')
    .map(({ name, strength }) => `${name} ${strength}`.trim())

  async function done(save: Promise<void>) {
    await save
    setEditing(null)
    setSaved(true)
    reload()
  }

  const rows = (items: [string, string][]) =>
    items.map(([label, value]) => (
      <li key={label} className={styles.value}>
        <span>{label}</span>
        <p>{value || 'Não informado'}</p>
      </li>
    ))

  const edit = (block: Block) =>
    canEdit && (
      <button
        type="button"
        className={styles.textButton}
        aria-label={`Editar ${BLOCKS[block].title.toLowerCase()}`}
        onClick={() => setEditing({ kind: 'block', block })}
      >
        Editar
      </button>
    )

  return (
    <div className={styles.page}>
      <PageHead title="Ficha" />
      <div className={styles.identity}>
        <p className={styles.fullName}>{profile.fullName}</p>
        <p className={styles.soft}>{ageFrom(profile.birthDate)} anos</p>
      </div>
      <p className={styles.allergy}>
        {profile.allergies.length ? (
          <>
            <TriangleAlert size={20} aria-hidden />
            Alergia: {profile.allergies.join(', ')}
          </>
        ) : (
          'Nenhuma alergia informada.'
        )}
      </p>
      {saved && (
        <p role="status" className={styles.soft}>
          Salvo
        </p>
      )}
      <Link to="/tarefas" className={`button ${styles.today}`}>
        Ver o plano de hoje
      </Link>

      <PlanSection title="Saúde" action={edit('health')}>
        {rows([
          ['Condições', profile.conditions.join(', ')],
          ['Como se locomove', profile.mobility],
          ['Remédios em uso', medicines.join(', ')],
          [
            'Plano de saúde',
            healthPlan ? `${healthPlan.name} ${healthPlan.number}` : '',
          ],
        ])}
      </PlanSection>

      <PlanSection title="Jeito e rotina" action={edit('care')}>
        {rows([
          ['Gostos e o que acalma', profile.personality],
          ['Acorda', routine.wakeUp],
          ['Refeições', routine.meals],
          ['Dorme', routine.bedtime],
          ['Precisa de companhia', profile.coverage],
        ])}
      </PlanSection>

      <PlanSection
        title="Contatos"
        action={
          canEdit && (
            <button
              type="button"
              className={styles.textButton}
              onClick={() => setEditing({ kind: 'contact' })}
            >
              Adicionar
            </button>
          )
        }
      >
        {plan.contacts.length === 0 && (
          <li className={styles.value}>
            <p>Nenhum contato cadastrado.</p>
          </li>
        )}
        {plan.contacts.map((contact) => (
          <li key={contact.id} className={styles.person}>
            <div className={styles.personText}>
              <strong>{contact.name}</strong>
              <span>
                {[contact.note, contact.phone].filter(Boolean).join(' · ')}
              </span>
            </div>
            {canEdit && (
              <button
                type="button"
                className={styles.textButton}
                aria-label={`Editar contato ${contact.name}`}
                onClick={() => setEditing({ kind: 'contact', contact })}
              >
                Editar
              </button>
            )}
            <a
              href={telHref(contact.phone)}
              className={styles.call}
              aria-label={`Ligar para ${contact.name}`}
            >
              <Phone size={20} aria-hidden />
            </a>
          </li>
        ))}
      </PlanSection>

      <PlanSection title="Dados pessoais" action={edit('identity')}>
        {rows([
          [
            'Nascimento',
            parseISODate(profile.birthDate).toLocaleDateString('pt-BR'),
          ],
          ['Endereço para informar ao 192', formatAddress(address)],
        ])}
      </PlanSection>

      {canEdit && (
        <Link to="/ficha/dados" className={styles.discreet}>
          Privacidade e dados
        </Link>
      )}

      <Sheet
        open={editing !== null}
        size="form"
        title={
          editing?.kind === 'block'
            ? BLOCKS[editing.block].title
            : editing?.contact
              ? 'Editar contato'
              : 'Novo contato'
        }
        onClose={() => setEditing(null)}
      >
        {editing?.kind === 'block' && (
          <EditForm
            key={editing.block}
            fields={BLOCKS[editing.block].fields(profile)}
            onSubmit={(values) =>
              done(
                saveProfile(
                  patient.id,
                  BLOCKS[editing.block].toProfile(values),
                ),
              )
            }
          />
        )}
        {editing?.kind === 'contact' && (
          <ContactForm
            key={editing.contact?.id ?? 'new'}
            contact={editing.contact}
            onSave={(contact) => done(saveContact(patient.id, contact))}
            onDelete={(id) => done(deleteContact(patient.id, id))}
          />
        )}
      </Sheet>
    </div>
  )
}
