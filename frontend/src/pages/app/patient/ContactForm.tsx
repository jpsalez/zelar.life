import { useState } from 'react'
import type { Contact } from '../../../api/plan.ts'
import FormError from '../../../components/FormError.tsx'
import { useAction } from '../../../hooks/useAction.ts'
import EditForm from './EditForm.tsx'
import styles from './Patient.module.css'

type ContactFormProps = {
  contact?: Contact
  onSave: (contact: Omit<Contact, 'id'> & { id?: string }) => Promise<void>
  onDelete: (id: string) => Promise<void>
}

const KINDS: { value: Contact['kind']; label: string }[] = [
  { value: 'family', label: 'Família' },
  { value: 'doctor', label: 'Médico' },
  { value: 'pharmacy', label: 'Farmácia' },
  { value: 'health_plan', label: 'Plano de saúde' },
  { value: 'emergency', label: 'Emergência' },
]

export default function ContactForm({
  contact,
  onSave,
  onDelete,
}: ContactFormProps) {
  const [confirming, setConfirming] = useState(false)
  const remove = useAction(onDelete)

  return (
    <>
      <EditForm
        fields={[
          {
            name: 'name',
            label: 'Nome',
            value: contact?.name ?? '',
            required: 'Escreva o nome.',
          },
          {
            name: 'phone',
            label: 'Telefone',
            type: 'tel',
            value: contact?.phone ?? '',
            required: 'Escreva o telefone.',
          },
          {
            name: 'kind',
            label: 'Tipo',
            value: contact?.kind ?? 'family',
            options: KINDS,
          },
          {
            name: 'note',
            label: 'Quem é (opcional)',
            value: contact?.note ?? '',
            placeholder: 'Ex.: Filha, Cardiologista',
          },
        ]}
        onSubmit={({ name, phone, kind, note }) =>
          onSave({
            id: contact?.id,
            name,
            phone,
            note,
            kind: kind as Contact['kind'],
          })
        }
      />
      {contact && (
        <div className={styles.below}>
          <button
            type="button"
            className={styles.textButton}
            disabled={remove.pending}
            onClick={() =>
              confirming ? remove.run(contact.id) : setConfirming(true)
            }
          >
            {confirming
              ? `Confirmar: remover ${contact.name}`
              : 'Remover contato'}
          </button>
          <FormError message={remove.error} />
        </div>
      )}
    </>
  )
}
