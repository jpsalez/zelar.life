import { Copy, Mail, MessageCircle } from 'lucide-react'
import { useState } from 'react'
import { firstName } from '../../../api/auth.ts'
import type { Role } from '../../../api/care.ts'
import { createInvitation, type Invitation } from '../../../api/people.ts'
import FormError from '../../../components/FormError.tsx'
import { useFormSubmit } from '../../../hooks/useFormSubmit.ts'
import Field from '../plan/Field.tsx'
import form from '../plan/PlanForm.module.css'
import { useAppContext } from '../useAppContext.ts'
import styles from './Patient.module.css'
import RoleChecks from './RoleChecks.tsx'

type InviteProps = {
  invitation: Invitation | null // já criado: só falta enviar
  onCreated: () => void
  onDone: () => void
}

const RELATIONS = [
  'Filha',
  'Filho',
  'Neta',
  'Neto',
  'Esposa',
  'Esposo',
  'Cuidadora',
  'Cuidador',
  'Outro',
]

export default function Invite({ invitation, onCreated, onDone }: InviteProps) {
  const { patient, user } = useAppContext()
  const [created, setCreated] = useState(invitation)
  const [name, setName] = useState('')
  const [relation, setRelation] = useState(RELATIONS[0])
  const [contact, setContact] = useState('')
  const [roles, setRoles] = useState<Role[]>([])
  const [copied, setCopied] = useState('')
  const { handleSubmit, error, pending } = useFormSubmit(async () => {
    if (!name.trim()) throw new Error('Escreva o nome.')
    const isPhone = contact.replace(/\D/g, '').length >= 10
    if (!contact.includes('@') && !isPhone) {
      throw new Error('Escreva o telefone com DDD ou o e-mail.')
    }
    if (roles.length === 0) {
      throw new Error('Escolha o que essa pessoa vai fazer.')
    }
    setCreated(
      await createInvitation(patient.id, {
        name,
        relation,
        contact,
        roles,
      }),
    )
    onCreated()
  })

  if (created) {
    const link = `${location.origin}/convite/${created.code}`
    const message = `${firstName(user)} convidou você para ajudar no cuidado de ${patient.name} pelo Zelar: ${link}`
    const byEmail = created.contact.includes('@')
    const sendHref = byEmail
      ? `mailto:${created.contact}?subject=Convite do Zelar&body=${encodeURIComponent(message)}`
      : `https://wa.me/55${created.contact.replace(/\D/g, '')}?text=${encodeURIComponent(message)}`

    return (
      <div className={styles.ready}>
        <p role="status">
          Convite de {created.name} pronto. Vale por 7 dias; agora envie.
        </p>
        <p className={styles.message}>{message}</p>
        <a href={sendHref} target="_blank" rel="noreferrer" className="button">
          {byEmail ? (
            <Mail size={20} aria-hidden />
          ) : (
            <MessageCircle size={20} aria-hidden />
          )}
          Enviar por {byEmail ? 'e-mail' : 'WhatsApp'}
        </a>
        <button
          type="button"
          className="button button-secondary"
          onClick={() =>
            navigator.clipboard.writeText(link).then(
              () => setCopied('Link copiado.'),
              () => setCopied('Não deu para copiar. Selecione o texto acima.'),
            )
          }
        >
          <Copy size={20} aria-hidden />
          Copiar link
        </button>
        <p role="status" className={styles.soft}>
          {copied}
        </p>
        <button type="button" className={styles.textButton} onClick={onDone}>
          Concluir
        </button>
      </div>
    )
  }

  return (
    <form className={form.form} onSubmit={handleSubmit} noValidate>
      <div className={form.fields}>
        <Field label="Nome">
          <input
            value={name}
            onChange={(event) => setName(event.target.value)}
          />
        </Field>
        <Field label="É o quê da família?" select>
          <select
            value={relation}
            onChange={(event) => setRelation(event.target.value)}
          >
            {RELATIONS.map((option) => (
              <option key={option}>{option}</option>
            ))}
          </select>
        </Field>
        <Field label="Celular ou e-mail">
          <input
            value={contact}
            onChange={(event) => setContact(event.target.value)}
          />
        </Field>
        <RoleChecks roles={roles} onChange={setRoles} />
      </div>
      <div className={form.footer}>
        <FormError message={error} />
        <button type="submit" className="button" disabled={pending}>
          Criar convite
        </button>
      </div>
    </form>
  )
}
