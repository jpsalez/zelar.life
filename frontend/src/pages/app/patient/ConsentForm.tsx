import { useState } from 'react'
import type { Consent, ConsentInput } from '../../../api/patient.ts'
import ChoiceGroup from '../../../components/ChoiceGroup.tsx'
import LegalLink from '../../../components/legal/LegalLink.tsx'
import FormError from '../../../components/FormError.tsx'
import { useFormSubmit } from '../../../hooks/useFormSubmit.ts'
import form from '../plan/PlanForm.module.css'
import CheckRow from './CheckRow.tsx'
import ConsentChoices from './ConsentChoices.tsx'
import styles from './Patient.module.css'

type ConsentFormProps = {
  patientName: string
  userName: string
  onSubmit: (consent: ConsentInput) => Promise<void>
}

export default function ConsentForm({
  patientName,
  userName,
  onSubmit,
}: ConsentFormProps) {
  const [givenAs, setGivenAs] = useState<Consent['givenAs'] | null>(null)
  const [declared, setDeclared] = useState(false)
  const [choices, setChoices] = useState({
    aiProcessing: false,
    photos: false,
  })
  const self = givenAs === 'patient'
  const ready = givenAs !== null && (self || declared)
  const { handleSubmit, error, pending } = useFormSubmit(async () => {
    if (!ready) return
    await onSubmit({
      givenAs,
      givenByName: self ? patientName : userName,
      healthData: true,
      declaredLegitimacy: declared,
      ...choices,
    })
  })

  return (
    <form className={styles.step} onSubmit={handleSubmit}>
      <div className={styles.soft}>
        Para cuidar de {patientName} pelo Zelar, guardamos dados de saúde,
        remédios, registros do dia e contatos. Dá para ver, corrigir e apagar
        quando quiser. Leia a <LegalLink document="privacy" />.
      </div>
      <ChoiceGroup
        label="Quem está consentindo?"
        options={[
          { value: 'patient', label: patientName },
          { value: 'family', label: 'Familiar' },
          { value: 'curator', label: 'Curador' },
        ]}
        value={givenAs}
        onChange={setGivenAs}
        compact
      />
      {givenAs && !self && (
        <CheckRow
          title={`Declaro que posso consentir por ${patientName}.`}
          checked={declared}
          onChange={setDeclared}
        />
      )}
      <CheckRow
        title="Dados de saúde (obrigatório)"
        text="Sem isso não há registro"
        checked
        disabled
      />
      <ConsentChoices choices={choices} onChange={setChoices} />
      <FormError message={error} />
      <div className={form.footer}>
        <button type="submit" className="button" disabled={!ready || pending}>
          Confirmar consentimento
        </button>
      </div>
    </form>
  )
}
