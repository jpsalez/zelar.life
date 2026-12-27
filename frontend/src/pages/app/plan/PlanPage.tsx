import { ChevronRight } from 'lucide-react'
import { useEffect, useRef, useState } from 'react'
import {
  type CarePlan,
  deleteCareNote,
  deletePlanItem,
  reactivatePlanItem,
  readPrescription,
  saveCareNote,
  saveMedication,
  saveRoutine,
  suspendPlanItem,
} from '../../../api/plan.ts'
import { CHANGED_MEANWHILE, errorMessage, hasCode } from '../../../api/http.ts'
import Segmented from '../../../components/Segmented.tsx'
import Sheet from '../../../components/Sheet.tsx'
import { useIsDesktop } from '../../../hooks/useIsDesktop.ts'
import { effectiveFromISO } from '../../../utils/date.ts'
import workspace from '../Workspace.module.css'
import { useAppContext } from '../useAppContext.ts'
import CareNotesTab from './CareNotesTab.tsx'
import ContactsTab from './ContactsTab.tsx'
import DetailPane from './DetailPane.tsx'
import MedicationsTab from './MedicationsTab.tsx'
import PlanActions from './PlanActions.tsx'
import PlanHeader from './PlanHeader.tsx'
import PlanHistory from './PlanHistory.tsx'
import PlanMessage from './PlanMessage.tsx'
import patientStyles from '../patient/Patient.module.css'
import styles from './PlanPage.module.css'
import PlanSheet from './PlanSheet.tsx'
import PlanSkeleton from './PlanSkeleton.tsx'
import {
  byClock,
  type PlanHandlers,
  refreshView,
  type View,
} from './planView.ts'
import RoutinesTab from './RoutinesTab.tsx'
import UndoToast from '../../../components/UndoToast.tsx'
import { usePlan } from './usePlan.ts'

type Tab = 'medications' | 'routines' | 'care'

const TABS: { value: Tab; label: string }[] = [
  { value: 'medications', label: 'Remédios' },
  { value: 'routines', label: 'Rotinas' },
  { value: 'care', label: 'Cuidados' },
]

const NEW_VIEWS: Record<Tab, View> = {
  medications: { kind: 'medication' },
  routines: { kind: 'routine' },
  care: { kind: 'care-note' },
}

type Saved = { id?: string; message: string }

const planItems = ({ medications, routines }: CarePlan) => [
  ...medications,
  ...routines,
]

// O item que o computador abre antes de a pessoa escolher: o primeiro da lista.
function firstItem({ medications, routines }: CarePlan, tab: Tab) {
  if (tab === 'medications') {
    const active = medications.filter(({ status }) => status === 'active')
    return (
      active.find(({ schedule }) => schedule.kind !== 'as_needed') ?? active[0]
    )
  }
  if (tab === 'routines') {
    return routines.filter(({ status }) => status === 'active').sort(byClock)[0]
  }
}

export default function PlanPage() {
  const { patient } = useAppContext()
  // Só o responsável edita e vê as mudanças anteriores.
  const canEdit = patient.role === 'responsible'
  // A foto é lida pela IA: exige o consentimento (spec 09).
  const canReadPhoto = !patient.assistantOff
  const { data, failed, more, reload, retry } = usePlan(patient.id, canEdit)
  const [tab, setTab] = useState<Tab>('medications')
  const [view, setView] = useState<View | null>(null)
  const [selectedId, setSelectedId] = useState<string>()
  const [saved, setSaved] = useState<Saved | null>(null)
  const [showHistory, setShowHistory] = useState(false)
  const isDesktop = useIsDesktop()
  // Muda a cada painel fechado ou foto lida: uma resposta que chega depois
  // (leitura cancelada, salvamento com o painel já fechado) fica para trás.
  const panel = useRef(0)
  const selectedTab = useRef<HTMLButtonElement>(null)
  const focusTabOnClose = useRef(false)

  const current = TABS.find(({ value }) => value === tab) ?? TABS[0]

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
    const updated = refreshView(view, fresh.plan)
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
    const fresh = await reload()
    if (token !== panel.current) return
    if (next) setView(next)
    else close()
    return fresh
  }

  // Grava o formulário e marca o item salvo na lista.
  async function saveItem(
    save: () => Promise<unknown>,
    message: string,
    id?: string,
    next?: View,
  ) {
    const known = new Set(data && planItems(data.plan).map((item) => item.id))
    const fresh = await commit(save, next)
    if (!fresh) return
    const savedId =
      id ?? planItems(fresh.plan).find((item) => !known.has(item.id))?.id
    setSelectedId(savedId)
    setSaved({ id: savedId, message })
  }

  const handlers: PlanHandlers = {
    onView(next) {
      if ('item' in next) setSelectedId(next.item.id)
      setView(next)
    },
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
      return saveItem(
        () => saveMedication(patient.id, input, options, editing),
        'Remédio salvo.',
        editing?.id,
        next,
      )
    },
    onSaveRoutine(input, effective) {
      const editing = view?.kind === 'routine' ? view.routine : undefined
      const options = { effectiveFrom: effectiveFromISO(effective) }
      return saveItem(
        () => saveRoutine(patient.id, input, options, editing),
        'Rotina salva.',
        editing?.id,
      )
    },
    async onSuspend(ref, reason, effective) {
      await commit(() =>
        suspendPlanItem(patient.id, ref, reason, effectiveFromISO(effective)),
      )
    },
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
    async onReactivate(ref) {
      await commit(() => reactivatePlanItem(patient.id, ref))
    },
    async onSaveNote(input, note) {
      const fresh = await commit(() => saveCareNote(patient.id, input, note))
      if (fresh) setSaved({ message: 'Cuidado salvo.' })
    },
    async onDeleteNote(note) {
      focusTabOnClose.current = true
      try {
        await commit(() => deleteCareNote(patient.id, note))
      } catch (error) {
        focusTabOnClose.current = false
        throw error
      }
    },
  }

  const add = () => setView(NEW_VIEWS[current.value])
  const photo =
    canEdit && canReadPhoto && current.value === 'medications'
      ? readPhoto
      : undefined
  const addLabel = canEdit ? 'Adicionar' : undefined

  // No computador o item aparece ao lado da lista; no celular, na folha.
  const items = data ? planItems(data.plan) : []
  const chosen = items.find((item) => item.id === selectedId)
  const inTab =
    chosen && ('strength' in chosen ? 'medications' : 'routines') === tab
  const shown = isDesktop
    ? inTab
      ? chosen
      : data && firstItem(data.plan, current.value)
    : undefined
  const marked = isDesktop ? shown?.id : saved?.id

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
    const { plan } = data
    const open = (item: Extract<View, { kind: 'detail' }>['item']) => {
      setSelectedId(item.id)
      setView({ kind: 'detail', item })
    }
    switch (current.value) {
      case 'medications':
        return (
          <>
            <MedicationsTab
              medications={plan.medications}
              canEdit={canEdit}
              selectedId={marked}
              onOpen={open}
              onAdd={add}
              onPhoto={canReadPhoto ? readPhoto : undefined}
            />
            {canEdit && (
              <button
                type="button"
                className={styles.history}
                onClick={() => setShowHistory(true)}
              >
                Ver mudanças anteriores
                <ChevronRight size={20} aria-hidden />
              </button>
            )}
          </>
        )
      case 'routines':
        return (
          <RoutinesTab
            routines={plan.routines}
            selectedId={marked}
            onOpen={open}
          />
        )
      case 'care':
        return plan.notes.length + plan.contacts.length === 0 ? (
          <PlanMessage title="Nenhum cuidado ou contato ainda." />
        ) : (
          <>
            <CareNotesTab
              notes={plan.notes}
              onOpen={
                canEdit
                  ? (note) => setView({ kind: 'care-note', note })
                  : undefined
              }
            />
            <ContactsTab contacts={plan.contacts} />
          </>
        )
    }
  }

  const tabs = (
    <Segmented
      label="Abas do plano"
      options={TABS}
      value={current.value}
      onChange={setTab}
      selectedRef={selectedTab}
    />
  )

  return (
    <div className={`${patientStyles.page} ${styles.page}`}>
      <PlanHeader onAdd={addLabel ? add : undefined} onPhoto={photo}>
        {isDesktop && tabs}
      </PlanHeader>
      <div className={workspace.workspace}>
        <div
          className={`${workspace.list} ${data && !failed && current.value === 'care' ? styles.care : ''}`}
        >
          {!isDesktop && <div className={styles.tabs}>{tabs}</div>}
          {body()}
        </div>
        {shown && (
          <DetailPane
            key={shown.id}
            item={shown}
            notice={view?.kind === 'detail' ? view.notice : undefined}
            canEdit={canEdit}
            {...handlers}
          />
        )}
      </div>
      <PlanActions addLabel={addLabel} onAdd={add} onPhoto={photo} />
      <PlanSheet
        view={isDesktop && view?.kind === 'detail' ? null : view}
        canEdit={canEdit}
        {...handlers}
      />
      <Sheet
        open={showHistory}
        title="Mudanças anteriores"
        onClose={() => setShowHistory(false)}
      >
        {data && (
          <PlanHistory
            history={data.history}
            onMore={data.hasMore ? more.run : undefined}
            pending={more.pending}
            error={more.error}
          />
        )}
      </Sheet>
      {saved && (
        <UndoToast
          key={saved.id}
          message={saved.message}
          onExpire={() => setSaved(null)}
        />
      )}
    </div>
  )
}
