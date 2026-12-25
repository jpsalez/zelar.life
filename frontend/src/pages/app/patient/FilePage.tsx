import { Phone, TriangleAlert } from 'lucide-react'
import { useCallback, useEffect, useState } from 'react'
import { Link } from 'react-router'
import { CHANGED_MEANWHILE, hasCode } from '../../../api/http.ts'
import { formatAddress, getProfile, saveProfile } from '../../../api/patient.ts'
import { deleteContact, getPlan, saveContact } from '../../../api/plan.ts'
import InlineNotice from '../../../components/InlineNotice.tsx'
import Sheet from '../../../components/Sheet.tsx'
import StatusMessage from '../../../components/StatusMessage.tsx'
import { parseISODate, todayISO } from '../../../utils/date.ts'
import PlanSection from '../plan/PlanSection.tsx'
import { useAppContext } from '../useAppContext.ts'
import ContactForm from './ContactForm.tsx'
import EditForm from './EditForm.tsx'
import MemorySection from './MemorySection.tsx'
import PageHead from './PageHead.tsx'
import { telHref } from './format.ts'
import styles from './Patient.module.css'
import { BLOCKS, type Block, describeCoverage } from './profileFields.ts'
import { useLoad } from './useLoad.ts'

type Editing =
  { kind: 'block'; block: Block } | { kind: 'contact'; contactId?: string }

const SAVED_MS = 5000

function ageFrom(birthDate: string) {
  const birth = parseISODate(birthDate)
  const today = parseISODate(todayISO())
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
  // Sobe quando outra pessoa mudou o que se editava: o formulário recomeça com
  // o que está gravado agora.
  const [conflicts, setConflicts] = useState(0)

  function edit(next: Editing | null) {
    setConflicts(0)
    setEditing(next)
  }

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

  async function done(save: Promise<unknown>) {
    try {
      await save
    } catch (error) {
      if (!hasCode(error, 'conflict')) throw error
      await reload()
      setConflicts((count) => count + 1)
      return
    }
    edit(null)
    setSaved(true)
    void reload()
  }

  const contact =
    editing?.kind === 'contact'
      ? plan.contacts.find(({ id }) => id === editing.contactId)
      : undefined

  const rows = (items: [label: string, value: string, hint?: string][]) =>
    items.map(([label, value, hint]) => (
      <li key={label} className={styles.value}>
        <span>{label}</span>
        <p>{value || 'Não informado'}</p>
        {hint && <span>{hint}</span>}
      </li>
    ))

  const editButton = (block: Block) =>
    canEdit && (
      <button
        type="button"
        className={styles.textButton}
        aria-label={`Editar ${BLOCKS[block].title.toLowerCase()}`}
        onClick={() => edit({ kind: 'block', block })}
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

      <PlanSection title="Saúde" action={editButton('health')}>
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

      <PlanSection title="Jeito e rotina" action={editButton('care')}>
        {rows([
          ['Gostos e o que acalma', profile.personality],
          ['Acorda', routine.wakeUp],
          ['Refeições', routine.meals, 'Vêm do plano de cuidados.'],
          ['Dorme', routine.bedtime],
          ['Precisa de companhia', describeCoverage(profile.coverage)],
        ])}
      </PlanSection>

      <MemorySection />

      <PlanSection
        title="Contatos"
        action={
          canEdit && (
            <button
              type="button"
              className={styles.textButton}
              onClick={() => edit({ kind: 'contact' })}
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
                onClick={() => edit({ kind: 'contact', contactId: contact.id })}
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

      <PlanSection title="Dados pessoais" action={editButton('identity')}>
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
            : editing?.contactId
              ? 'Editar contato'
              : 'Novo contato'
        }
        onClose={() => edit(null)}
      >
        <InlineNotice message={conflicts ? CHANGED_MEANWHILE : ''} />
        {editing?.kind === 'block' && (
          <EditForm
            key={`${editing.block}:${conflicts}`}
            fields={BLOCKS[editing.block].fields(profile)}
            onSubmit={(values) =>
              done(
                saveProfile(
                  patient.id,
                  profile.version,
                  BLOCKS[editing.block].toProfile(values, profile),
                ),
              )
            }
          />
        )}
        {editing?.kind === 'contact' && (
          <ContactForm
            key={`${contact?.id ?? 'new'}:${contact?.version}`}
            contact={contact}
            onSave={(input) => done(saveContact(patient.id, input, contact))}
            onDelete={(contact) => done(deleteContact(patient.id, contact))}
          />
        )}
      </Sheet>
    </div>
  )
}
