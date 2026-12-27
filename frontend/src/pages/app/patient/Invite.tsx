import { useState } from 'react'
import type { Role } from '../../../api/care.ts'
import { createInvitation, type Invitation } from '../../../api/people.ts'
import FormError from '../../../components/FormError.tsx'
import { useFormSubmit } from '../../../hooks/useFormSubmit.ts'
import Field from '../plan/Field.tsx'
import form from '../plan/PlanForm.module.css'
import { useAppContext } from '../useAppContext.ts'
import patientStyles from './Patient.module.css'
import { FAMILY_RELATIONS, PROFESSIONAL_RELATIONS, toRoles } from './format.ts'
import RoleFields from './RoleFields.tsx'

type InviteProps = {
  onCreated: (invitation: Invitation) => void
}

export default function Invite({ onCreated }: InviteProps) {
  const { patient } = useAppContext()
  const [name, setName] = useState('')
  const [chosen, setRelation] = useState('')
  const [contact, setContact] = useState('')
  const [roles, setRoles] = useState<Role[]>(() => toRoles(true, false))
  const family = roles.includes('family')
  const relations = family ? FAMILY_RELATIONS : PROFESSIONAL_RELATIONS
  const relation = relations.includes(chosen) ? chosen : relations[0]
  const { handleSubmit, error, pending } = useFormSubmit(async () => {
    if (!name.trim()) throw new Error('Escreva o nome.')
    const isPhone = contact.replace(/\D/g, '').length >= 10
    if (!contact.includes('@') && !isPhone) {
      throw new Error('Escreva o telefone com DDD ou o e-mail.')
    }
    onCreated(
      await createInvitation(patient.id, { name, relation, contact, roles }),
    )
  })

  return (
    <form className={form.form} onSubmit={handleSubmit} noValidate>
      <div className={form.fields}>
        <Field label="Nome">
          <input
            value={name}
            onChange={(event) => setName(event.target.value)}
          />
        </Field>
        <RoleFields roles={roles} onChange={setRoles}>
          <Field label={family ? 'Parentesco' : 'Função'} select>
            <select
              value={relation}
              onChange={(event) => setRelation(event.target.value)}
            >
              {relations.map((option) => (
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
        </RoleFields>
        <p className={patientStyles.soft}>
          Você recebe um link para mandar à pessoa.
        </p>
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
