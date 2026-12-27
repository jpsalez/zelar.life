import { ChevronRight, Pencil, Phone, TriangleAlert } from 'lucide-react'
import { useCallback, useEffect, useState } from 'react'
import { Link } from 'react-router'
import { CHANGED_MEANWHILE, hasCode } from '../../../api/http.ts'
import {
  formatAddress,
  getConsent,
  getProfile,
  saveProfile,
} from '../../../api/patient.ts'
import { deleteContact, getPlan, saveContact } from '../../../api/plan.ts'
import Avatar from '../../../components/Avatar.tsx'
import InlineNotice from '../../../components/InlineNotice.tsx'
import Sheet from '../../../components/Sheet.tsx'
import StatusMessage from '../../../components/StatusMessage.tsx'
import { useIsDesktop } from '../../../hooks/useIsDesktop.ts'
import { parseISODate, todayISO } from '../../../utils/date.ts'
import { initials } from '../../../utils/initials.ts'
import TalkButton from '../assistant/TalkButton.tsx'
import PlanActions from '../plan/PlanActions.tsx'
import { useAppContext } from '../useAppContext.ts'
import ContactForm from './ContactForm.tsx'
import EditForm from './EditForm.tsx'
import FactsSection from './FactsSection.tsx'
import FileCard from './FileCard.tsx'
import styles from './File.module.css'
import { formatDay, telHref } from './format.ts'
import PageHead from './PageHead.tsx'
import patientStyles from './Patient.module.css'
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

const rows = (items: [label: string, value: string, hint?: string][]) => (
  <ul className={styles.rows}>
    {items.map(([label, value, hint]) => (
      <li key={label}>
        <span>{label}</span>
        <p>{value || 'Não informado'}</p>
        {hint && <span>{hint}</span>}
      </li>
    ))}
  </ul>
)

export default function FilePage() {
  const { patient } = useAppContext()
  const canEdit = patient.role === 'responsible'
  const load = useCallback(
    () =>
      Promise.all([
        getProfile(patient.id),
        getPlan(patient.id),
        canEdit ? getConsent(patient.id) : null,
      ]).then(([profile, plan, consent]) => ({ profile, plan, consent })),
    [patient.id, canEdit],
  )
  const { data, failed, reload } = useLoad(load)
  const isDesktop = useIsDesktop()
  // No celular, rotina, contatos e privacidade ficam recolhidos.
  const [expanded, setExpanded] = useState(false)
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
      <div className={patientStyles.page}>
        <PageHead title="Ficha" talk={false} />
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

  const { profile, plan, consent } = data
  const { address, healthPlan, routine, allergies } = profile
  const medicines = plan.medications
    .filter(({ status }) => status === 'active')
    .map(({ name, strength }) => `${name} ${strength}`.trim())
  const age = `${ageFrom(profile.birthDate)} anos`
  const birth = parseISODate(profile.birthDate).toLocaleDateString('pt-BR', {
    day: 'numeric',
    month: 'long',
    year: 'numeric',
  })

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

  const editButton = (block: Block) =>
    canEdit && (
      <button
        type="button"
        className="text-action"
        aria-label={`Editar ${BLOCKS[block].title.toLowerCase()}`}
        onClick={() => edit({ kind: 'block', block })}
      >
        Editar
      </button>
    )

  const health = (
    <FileCard title="Saúde" action={editButton('health')}>
      {rows([
        ['Condições', profile.conditions.join(', ')],
        ['Como se locomove', profile.mobility],
        ['Remédios em uso', medicines.join(', ')],
        [
          'Plano de saúde',
          healthPlan ? `${healthPlan.name} ${healthPlan.number}` : '',
        ],
      ])}
    </FileCard>
  )

  const care = (
    <FileCard title="Jeito e rotina" action={editButton('care')}>
      <ul className={styles.times}>
        {[
          ['Acorda', routine.wakeUp],
          ['Dorme', routine.bedtime],
        ].map(([label, time]) => (
          <li key={label}>
            <strong>{time || '—'}</strong>
            <span>{label}</span>
          </li>
        ))}
      </ul>
      {rows([
        ['Refeições', routine.meals, 'Vêm do plano de cuidados.'],
        ['Precisa de companhia', describeCoverage(profile)],
        ['Gostos e o que acalma', profile.personality],
      ])}
    </FileCard>
  )

  const contacts = (
    <FileCard
      title="Contatos"
      action={
        canEdit && (
          <button
            type="button"
            className="text-action"
            aria-label="Adicionar contato"
            onClick={() => edit({ kind: 'contact' })}
          >
            Adicionar
          </button>
        )
      }
    >
      <ul className={styles.rows}>
        {plan.contacts.length === 0 && <li>Nenhum contato cadastrado.</li>}
        {plan.contacts.map((contact) => (
          <li key={contact.id} className={styles.contact}>
            <div>
              <strong>{contact.name}</strong>
              <span>
                {contact.note && `${contact.note}, `}
                <span className={styles.phone}>{contact.phone}</span>
              </span>
            </div>
            {canEdit && (
              <button
                type="button"
                className={isDesktop ? styles.icon : 'text-action'}
                aria-label={`Editar contato ${contact.name}`}
                onClick={() => edit({ kind: 'contact', contactId: contact.id })}
              >
                {isDesktop ? <Pencil size={18} aria-hidden /> : 'Editar'}
              </button>
            )}
            <a
              href={telHref(contact.phone)}
              className={`${styles.icon} ${styles.call}`}
              aria-label={`Ligar para ${contact.name}`}
            >
              <Phone size={20} aria-hidden />
            </a>
          </li>
        ))}
      </ul>
    </FileCard>
  )

  const privacy = canEdit && (
    <FileCard
      title="Privacidade e dados"
      action={
        <Link to="/ficha/dados" className="text-action">
          Abrir
        </Link>
      }
    >
      {rows(
        consent
          ? [
              [
                'Autorização',
                `${consent.givenByName}, ${formatDay(consent.givenAt)}`,
              ],
              ['Uso da IA', consent.aiProcessing ? 'Permitido' : 'Desligado'],
            ]
          : [['Autorização', 'Consentimento revogado']],
      )}
    </FileCard>
  )

  return (
    <div className={`${patientStyles.page} ${styles.file}`}>
      <PageHead title="Ficha" talk={false} />
      <div className={`${styles.identity} ${isDesktop ? 'card' : ''}`}>
        <div className={styles.who}>
          <Avatar label={initials(profile.fullName)} className={styles.face} />
          <div>
            <p className={styles.name}>{profile.fullName}</p>
            <p className={patientStyles.soft}>
              {age}, {isDesktop ? `nascimento em ${birth}` : address.city}
            </p>
            {isDesktop && (
              <p className={patientStyles.soft}>{formatAddress(address)}</p>
            )}
          </div>
          {isDesktop && editButton('identity')}
          <TalkButton place="head" />
        </div>
        <p className={styles.allergy}>
          {allergies.length > 0 && <TriangleAlert size={22} aria-hidden />}
          {!allergies.length && 'Nenhuma alergia informada.'}
          {allergies.length > 0 &&
            (isDesktop ? (
              <span>
                <small>Alergias</small>
                {allergies.join(', ')}
              </span>
            ) : (
              `Alergia: ${allergies.join(', ')}`
            ))}
        </p>
      </div>
      {saved && (
        <p role="status" className={patientStyles.soft}>
          Salvo
        </p>
      )}

      {isDesktop ? (
        <div className={styles.columns}>
          {health}
          {care}
          <FactsSection />
          {contacts}
          {privacy}
        </div>
      ) : (
        <div className={styles.column}>
          {health}
          <FactsSection />
          {expanded ? (
            <>
              {care}
              {contacts}
              <FileCard title="Dados pessoais" action={editButton('identity')}>
                {rows([
                  ['Nascimento', birth],
                  ['Endereço para informar ao 192', formatAddress(address)],
                ])}
              </FileCard>
              {privacy}
            </>
          ) : (
            <button
              type="button"
              className={`card ${styles.more}`}
              onClick={() => setExpanded(true)}
            >
              {canEdit
                ? 'Rotina, contatos e privacidade'
                : 'Rotina, contatos e dados pessoais'}
              <ChevronRight size={20} aria-hidden />
            </button>
          )}
        </div>
      )}

      {!isDesktop && (
        <Link
          to="/tarefas"
          className={`button button-secondary ${styles.today}`}
        >
          Ver o plano de hoje
        </Link>
      )}

      <PlanActions />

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
