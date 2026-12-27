import { useState } from 'react'
import { type Medication, planItemTitle } from '../../../api/plan.ts'
import { addSupply } from '../../../api/supplies.ts'
import FormError from '../../../components/FormError.tsx'
import InlineNotice from '../../../components/InlineNotice.tsx'
import { useAction } from '../../../hooks/useAction.ts'
import { useIsDesktop } from '../../../hooks/useIsDesktop.ts'
import { useAppContext } from '../useAppContext.ts'

const TITLE_MAX = 80 // o limite do nome na Reposição

// "Está acabando": põe o remédio na Reposição, sem contar estoque.
export default function RunningLow({ medication }: { medication: Medication }) {
  const { patient } = useAppContext()
  const isDesktop = useIsDesktop()
  const [notice, setNotice] = useState('')
  const add = useAction(async () => {
    setNotice('')
    const supply = await addSupply(patient.id, {
      title: planItemTitle(medication).slice(0, TITLE_MAX),
      urgent: false,
      medicationId: medication.id,
    })
    if (supply?.alreadyListed) return setNotice('Já está na Reposição.')
    setNotice(supply ? 'Está na Reposição.' : 'Aguardando envio.')
  })

  return (
    <>
      <InlineNotice message={notice} done />
      <FormError message={add.error} />
      <button
        type="button"
        className="button button-secondary"
        disabled={add.pending}
        onClick={add.run}
      >
        {isDesktop ? 'Pedir reposição' : 'Está acabando'}
      </button>
    </>
  )
}
