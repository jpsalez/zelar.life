import { Check } from 'lucide-react'
import { useCallback, useState } from 'react'
import { errorMessage, hasCode } from '../../../api/http.ts'
import {
  addSupply,
  claimSupply,
  completeSupply,
  editSupply,
  getSupplies,
  releaseSupply,
  removeSupply,
  type Supply,
  type SupplyDraft,
  undoSupply,
} from '../../../api/supplies.ts'
import FormError from '../../../components/FormError.tsx'
import InlineNotice from '../../../components/InlineNotice.tsx'
import Sheet from '../../../components/Sheet.tsx'
import StatusMessage from '../../../components/StatusMessage.tsx'
import UndoToast from '../../../components/UndoToast.tsx'
import { useAction } from '../../../hooks/useAction.ts'
import { useIsDesktop } from '../../../hooks/useIsDesktop.ts'
import { useDisconnectedRefresh } from '../../../hooks/useDisconnectedRefresh.ts'
import { useTabReturn } from '../../../hooks/useTabReturn.ts'
import { useSyncChange } from '../../../offline/useOffline.ts'
import PageHead from '../patient/PageHead.tsx'
import patientStyles from '../patient/Patient.module.css'
import { useLoad } from '../patient/useLoad.ts'
import PlanActions from '../plan/PlanActions.tsx'
import workspace from '../Workspace.module.css'
import { useAppContext } from '../useAppContext.ts'
import DoneSupplies from './DoneSupplies.tsx'
import styles from './Supplies.module.css'
import SupplyDetail from './SupplyDetail.tsx'
import SupplyForm from './SupplyForm.tsx'
import SupplyGroup from './SupplyGroup.tsx'
import SupplyRow from './SupplyRow.tsx'

const ADD_LABEL = 'Adicionar item'
// Outra pessoa chegou antes: a lista se acerta e diz o que houve.
const STALE = ['already_claimed', 'item_closed']

type Step = (supply: Supply) => Promise<unknown>
type Undoable = { supply: Supply; message: string }

// A lista do que falta na casa do paciente (spec 13).
export default function SuppliesPage() {
  const { patient, user, refreshSummary } = useAppContext()
  const load = useCallback(() => getSupplies(patient.id), [patient.id])
  const { data, failed, reload } = useLoad(load)
  const [form, setForm] = useState<{ supply?: Supply } | null>(null)
  const [openId, setOpenId] = useState<string | null>(null)
  const [notice, setNotice] = useState('')
  const [undoable, setUndoable] = useState<Undoable | null>(null)
  const waiting = data?.filter(({ status }) => status !== 'done') ?? []
  const done = data?.filter(({ status }) => status === 'done') ?? []
  const isDesktop = useIsDesktop()
  const chosen = waiting.find(({ id }) => id === openId)
  // No computador sempre há um item aberto ao lado da lista.
  const open = isDesktop ? (chosen ?? waiting[0]) : chosen
  const sheetOpen = !isDesktop && open !== undefined
  const marked = isDesktop ? open?.id : undoable?.supply.id

  useDisconnectedRefresh(refreshSummary, failed) // sobe a `revision`, e o `useLoad` busca
  useSyncChange(() => void reload())
  useTabReturn(() => void reload())

  const act = useAction(
    async (step: Step, supply: Supply, undoMessage?: string) => {
      setNotice('')
      setUndoable(null)
      try {
        await step(supply)
        if (!isDesktop) setOpenId(null)
        if (undoMessage) setUndoable({ supply, message: undoMessage })
      } catch (error) {
        if (!hasCode(error, ...STALE)) throw error
        setOpenId(null)
        setNotice(errorMessage(error))
      } finally {
        await reload()
      }
    },
  )
  const claim = (supply: Supply) =>
    act.run(claimSupply, supply, `Você vai comprar ${supply.title}.`)
  const complete = (supply: Supply) =>
    act.run(completeSupply, supply, `${supply.title} chegou.`)

  async function save(draft: SupplyDraft, editing?: Supply) {
    const saved = editing
      ? await editSupply(editing, draft)
      : await addSupply(patient.id, draft)
    setForm(null)
    setNotice(saved?.alreadyListed ? `${saved.title} já está na lista.` : '')
    await reload()
  }

  const rows = (items: Supply[]) =>
    items.map((supply) => (
      <SupplyRow
        key={supply.id}
        supply={supply}
        userId={user.id}
        busy={act.pending}
        selected={supply.id === marked}
        onOpen={() => {
          act.reset()
          setOpenId(supply.id)
        }}
        onAct={() =>
          supply.status === 'claimed' ? complete(supply) : claim(supply)
        }
      />
    ))
  const missing = waiting.filter(({ status }) => status === 'open')
  const claimed = waiting.filter(({ status }) => status === 'claimed')
  const detail = (supply: Supply, error: string) => (
    <SupplyDetail
      key={supply.id}
      supply={supply}
      busy={act.pending}
      error={error}
      onClaim={() => claim(supply)}
      onComplete={() => complete(supply)}
      onRelease={() => act.run(releaseSupply, supply)}
      onRemove={() => act.run(removeSupply, supply)}
      onEdit={() => {
        if (!isDesktop) setOpenId(null)
        setForm({ supply })
      }}
    />
  )

  return (
    <div className={patientStyles.page}>
      <PageHead
        title="Reposição"
        addLabel={ADD_LABEL}
        onAdd={() => setForm({})}
      />
      <InlineNotice message={notice} />
      {!sheetOpen && <FormError message={act.error} />}
      {failed && (
        <StatusMessage
          kind="error"
          message="Não consegui carregar a lista."
          onRetry={reload}
        />
      )}
      {!failed && !data && (
        <StatusMessage kind="loading" message="Carregando..." />
      )}
      {!failed && data && (
        <div className={workspace.workspace}>
          <div className={`${workspace.list} ${styles.lists}`}>
            {waiting.length === 0 && (
              <div className={styles.empty} role="status">
                <Check size={32} aria-hidden />
                <h2>Nada faltando</h2>
                <p>Quando algo acabar, anote aqui.</p>
              </div>
            )}
            {missing.length > 0 && (
              <SupplyGroup
                title={`${missing.length === 1 ? 'Falta' : 'Faltam'} ${missing.length}`}
              >
                {rows(missing)}
              </SupplyGroup>
            )}
            {claimed.length > 0 && (
              <SupplyGroup title="Já tem quem compre">
                {rows(claimed)}
              </SupplyGroup>
            )}
            <DoneSupplies supplies={done} />
          </div>
          {isDesktop && open && (
            <section
              key={open.id}
              className={workspace.detail}
              aria-label={open.title}
            >
              <h2 className={workspace.title}>{open.title}</h2>
              {detail(open, '')}
            </section>
          )}
        </div>
      )}

      <Sheet
        open={sheetOpen}
        title={open?.title ?? ''}
        onClose={() => setOpenId(null)}
      >
        {sheetOpen && detail(open, act.error)}
      </Sheet>
      <Sheet
        open={form !== null}
        size="dialog"
        title={form?.supply ? 'Editar item' : 'O que está faltando?'}
        onClose={() => setForm(null)}
      >
        {form && <SupplyForm supply={form.supply} onSave={save} />}
      </Sheet>
      <PlanActions addLabel={ADD_LABEL} onAdd={() => setForm({})} />
      {undoable && (
        <UndoToast
          key={undoable.supply.id + undoable.message}
          message={undoable.message}
          onUndo={() => act.run(undoSupply, undoable.supply)}
          onExpire={() => setUndoable(null)}
        />
      )}
    </div>
  )
}
