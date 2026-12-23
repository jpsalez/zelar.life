import { useEffect, useRef, useState } from 'react'
import {
  deletePlanItem,
  reactivatePlanItem,
  readPrescription,
  saveMedication,
  saveRoutine,
  suspendPlanItem,
} from '../../../api/plan.ts'
import { effectiveFromISO } from '../../../utils/date.ts'
import { useAppContext } from '../useAppContext.ts'
import CareNotesTab from './CareNotesTab.tsx'
import ContactsTab from './ContactsTab.tsx'
import HistoryTab from './HistoryTab.tsx'
import MedicationsTab from './MedicationsTab.tsx'
import PlanActions from './PlanActions.tsx'
import PlanHeader from './PlanHeader.tsx'
import PlanMessage from './PlanMessage.tsx'
import styles from './PlanPage.module.css'
import PlanSheet from './PlanSheet.tsx'
import PlanSkeleton from './PlanSkeleton.tsx'
import type { PlanHandlers, View } from './planView.ts'
import RoutinesTab from './RoutinesTab.tsx'
import { usePlan } from './usePlan.ts'

type Tab = 'medications' | 'routines' | 'notes' | 'contacts' | 'history'

// `add`: o botão da aba. Cuidados e Contatos só leem até ter formulário.
const TABS: { value: Tab; label: string; add?: string }[] = [
  { value: 'medications', label: 'Medicações', add: 'Medicação' },
  { value: 'routines', label: 'Rotinas', add: 'Rotina' },
  { value: 'notes', label: 'Cuidados' },
  { value: 'contacts', label: 'Contatos' },
  { value: 'history', label: 'Histórico' },
]

export default function PlanPage() {
  const { patient } = useAppContext()
  // Só o responsável edita e vê o Histórico.
  const canEdit = patient.role === 'responsible'
  // A foto é lida pela IA: exige o consentimento (spec 09).
  const canReadPhoto = !patient.assistantOff
  const { data, failed, reload, retry } = usePlan(patient.id, canEdit)
  const [tab, setTab] = useState<Tab>('medications')
  const [view, setView] = useState<View | null>(null)
  // Muda a cada painel fechado ou foto lida: uma resposta que chega depois
  // (leitura cancelada, salvamento com o painel já fechado) fica para trás.
  const panel = useRef(0)
  const selectedTab = useRef<HTMLButtonElement>(null)
  const focusTabOnClose = useRef(false)

  const tabs = TABS.filter(({ value }) => canEdit || value !== 'history')
  const current = tabs.find(({ value }) => value === tab) ?? tabs[0]

  // Chamada também pelo evento `close` do dialog, depois de o painel já ter
  // fechado: só age se ainda houver painel.
  function close() {
    if (view === null) return
    panel.current++
    setView(null)
  }

  // O foco só pode ir para a aba depois de o dialog fechar (que devolve o foco
  // ao botão de origem); este efeito roda depois do efeito do Sheet.
  useEffect(() => {
    if (view !== null || !focusTabOnClose.current) return
    focusTabOnClose.current = false
    selectedTab.current?.focus()
  }, [view])

  async function readPhoto(photo: File) {
    const token = ++panel.current
    setView({ kind: 'reading' })
    const items = await readPrescription(photo).catch(() => [])
    if (token !== panel.current) return
    setView(
      items.length
        ? { kind: 'medication', prescription: { items, index: 0 } }
        : { kind: 'unreadable' },
    )
  }

  // Grava, busca o plano de novo e segue para `next` (a próxima receita) ou
  // fecha. Se o painel foi fechado nesse meio-tempo, não faz mais nada.
  async function commit(save: () => Promise<unknown>, next?: View) {
    const token = panel.current
    await save()
    await reload()
    if (token !== panel.current) return
    if (next) setView(next)
    else close()
  }

  const handlers: PlanHandlers = {
    onView: setView,
    onClose: close,
    onPhoto: readPhoto,
    onSaveMedication(input, effective) {
      const items = view?.kind === 'medication' ? view.prescription : undefined
      const next: View | undefined =
        items && items.index + 1 < items.items.length
          ? {
              kind: 'medication',
              prescription: { ...items, index: items.index + 1 },
            }
          : undefined
      return commit(
        () => saveMedication(patient.id, input, effectiveFromISO(effective)),
        next,
      )
    },
    onSaveRoutine: (input, effective) =>
      commit(() => saveRoutine(patient.id, input, effectiveFromISO(effective))),
    onSuspend: (ref, reason, effective) =>
      commit(() =>
        suspendPlanItem(patient.id, ref, reason, effectiveFromISO(effective)),
      ),
    async onDelete(ref) {
      // A linha de onde o painel saiu deixa de existir; o foco vai para a aba.
      focusTabOnClose.current = true
      try {
        await commit(() => deletePlanItem(patient.id, ref))
      } catch (error) {
        focusTabOnClose.current = false
        throw error
      }
    },
    onReactivate: (ref) => commit(() => reactivatePlanItem(patient.id, ref)),
  }

  const add = () =>
    setView(
      current.value === 'routines'
        ? { kind: 'routine' }
        : { kind: 'medication' },
    )

  function body() {
    if (failed) {
      return (
        <PlanMessage
          alert
          title="Não foi possível carregar o plano."
          text="Confira a conexão e tente de novo."
        >
          <button
            type="button"
            className="button button-secondary"
            onClick={retry}
          >
            Tentar de novo
          </button>
        </PlanMessage>
      )
    }
    if (!data) return <PlanSkeleton />
    const { plan, history } = data
    const open = (item: Extract<View, { kind: 'detail' }>['item']) =>
      setView({ kind: 'detail', item })
    switch (current.value) {
      case 'medications':
        return (
          <MedicationsTab
            medications={plan.medications}
            canEdit={canEdit}
            onOpen={open}
            onAdd={add}
            onPhoto={canReadPhoto ? readPhoto : undefined}
          />
        )
      case 'routines':
        return <RoutinesTab routines={plan.routines} onOpen={open} />
      case 'notes':
        return <CareNotesTab notes={plan.notes} />
      case 'contacts':
        return <ContactsTab contacts={plan.contacts} />
      case 'history':
        return <HistoryTab history={history} />
    }
  }

  return (
    <div className={styles.page} data-plan>
      <PlanHeader
        tabs={tabs}
        tab={current.value}
        onTab={setTab}
        addLabel={canEdit ? current.add : undefined}
        onAdd={add}
        tabRef={selectedTab}
      />
      {body()}
      {canEdit && (
        <PlanActions
          addLabel={current.add}
          onAdd={add}
          onPhoto={
            canReadPhoto && current.value === 'medications'
              ? readPhoto
              : undefined
          }
        />
      )}
      <PlanSheet view={view} canEdit={canEdit} {...handlers} />
    </div>
  )
}
