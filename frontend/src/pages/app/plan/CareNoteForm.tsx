import { useState } from 'react'
import type { CareNote, CareNoteInput } from '../../../api/plan.ts'
import ChoiceGroup from '../../../components/ChoiceGroup.tsx'
import FormError from '../../../components/FormError.tsx'
import { useAction } from '../../../hooks/useAction.ts'
import { useFormSubmit } from '../../../hooks/useFormSubmit.ts'
import Field from './Field.tsx'
import styles from './PlanForm.module.css'

type CareNoteFormProps = {
  note?: CareNote
  onSave: (input: CareNoteInput) => Promise<void>
  onDelete: (note: CareNote) => Promise<void>
}

const KINDS: { value: CareNote['kind']; label: string }[] = [
  { value: 'restriction', label: 'Restrição' },
  { value: 'protocol', label: 'O que fazer se...' },
]

const WORDS = {
  restriction: {
    title: 'Restrição',
    titleExample: 'Ex.: sem açúcar',
    text: 'O que saber',
  },
  protocol: {
    title: 'Situação',
    titleExample: 'Ex.: se a pressão passar de 16 por 10',
    text: 'O que fazer',
  },
}

export default function CareNoteForm({
  note,
  onSave,
  onDelete,
}: CareNoteFormProps) {
  const [kind, setKind] = useState(note?.kind ?? 'restriction')
  const [title, setTitle] = useState(note?.title ?? '')
  const [text, setText] = useState(note?.text ?? '')
  const [confirming, setConfirming] = useState(false)
  const remove = useAction(onDelete)
  const words = WORDS[kind]
  const { handleSubmit, error, pending } = useFormSubmit(async () => {
    if (!title.trim() || !text.trim()) {
      throw new Error('Preencha os dois campos.')
    }
    await onSave({ kind, title: title.trim(), text: text.trim() })
  })

  return (
    <form className={styles.form} onSubmit={handleSubmit} noValidate>
      <div className={styles.fields}>
        <ChoiceGroup
          label="Tipo"
          options={KINDS}
          value={kind}
          onChange={setKind}
          compact
        />
        <Field label={words.title}>
          <input
            maxLength={120}
            placeholder={words.titleExample}
            value={title}
            onChange={(event) => setTitle(event.target.value)}
          />
        </Field>
        <Field label={words.text}>
          <textarea
            rows={4}
            maxLength={2000}
            value={text}
            onChange={(event) => setText(event.target.value)}
          />
        </Field>
        {note && (
          <div>
            <button
              type="button"
              className="text-action"
              disabled={remove.pending}
              onClick={() =>
                confirming ? remove.run(note) : setConfirming(true)
              }
            >
              {confirming ? 'Confirmar: excluir' : 'Excluir'}
            </button>
            <FormError message={remove.error} />
          </div>
        )}
      </div>
      <div className={styles.footer}>
        <FormError message={error} />
        <button type="submit" className="button" disabled={pending}>
          Salvar
        </button>
      </div>
    </form>
  )
}
