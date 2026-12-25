import { useEffect, useRef, useState } from 'react'
import {
  deletePlanItem,
  reactivatePlanItem,
  readPrescription,
  saveMedication,
  saveRoutine,
  suspendPlanItem,
} from '../../../api/plan.ts'
import { CHANGED_MEANWHILE, errorMessage, hasCode } from '../../../api/http.ts'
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
import { type PlanHandlers, refreshView, type View } from './planView.ts'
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
  const { data, failed, more, reload, retry } = usePlan(patient.id, canEdit)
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
    const next = await readPrescription(patient.id, photo).then(
      (items): View =>
        items.length
          ? { kind: 'medication', prescription: { items, index: 0 } }
          : { kind: 'unreadable' },
      (error): View => ({ kind: 'unreadable', message: errorMessage(error) }),
    )
    if (token === panel.current) setView(next)
  }

  // Outra pessoa mudou o item: o painel passa a mostrar o que está gravado.
  // Se o item saiu do plano, o painel fica como está, com o que foi digitado.
  async function showCurrent(token: number, error: unknown) {
    focusTabOnClose.current = false
    const fresh = await reload()
    if (token !== panel.current) return
    if (!fresh || !view) throw error
    const { medications, routines } = fresh.plan
    const updated = refreshView(view, [...medications, ...routines])
    if (!updated) throw new Error('Esse item saiu do plano.')
    if (!hasCode(error, 'conflict')) throw error
    setView({ ...updated, notice: CHANGED_MEANWHILE })
  }

  // Grava, busca o plano de novo e segue para `next` (a próxima receita) ou
  // fecha. Se o painel foi fechado nesse meio-tempo, não faz mais nada.
  async function commit(save: () => Promise<unknown>, next?: View) {
    const token = panel.current
    try {
      await save()
    } catch (error) {
      if (!hasCode(error, 'conflict', 'not_found')) throw error
      return showCurrent(token, error)
    }
    await reload()
    if (token !== panel.current) return
    if (next) setView(next)
    else close()
  }

  const handlers: PlanHandlers = {
    onView: setView,
    onClose: close,
    onPhoto: readPhoto,
    onSaveMedication(input, effective, confirmAllergy) {
      const editing = view?.kind === 'medication' ? view.medication : undefined
      const items = view?.kind === 'medication' ? view.prescription : undefined
      const next: View | undefined =
        items && items.index + 1 < items.items.length
          ? {
              kind: 'medication',
              prescription: { ...items, index: items.index + 1 },
            }
          : undefined
      const options = {
        effectiveFrom: effectiveFromISO(effective),
        confirmAllergy,
      }
      return commit(
        () => saveMedication(patient.id, input, options, editing),
        next,
      )
    },
    onSaveRoutine(input, effective) {
      const editing = view?.kind === 'routine' ? view.routine : undefined
      const options = { effectiveFrom: effectiveFromISO(effective) }
      return commit(() => saveRoutine(patient.id, input, options, editing))
    },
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
    const { plan, history, hasMore } = data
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
        return (
          <HistoryTab
            history={history}
            onMore={hasMore ? more.run : undefined}
            pending={more.pending}
            error={more.error}
          />
        )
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
