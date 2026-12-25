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
import { useTabReturn } from '../../../hooks/useTabReturn.ts'
import { useSyncChange } from '../../../offline/useOffline.ts'
import PageHead from '../patient/PageHead.tsx'
import patientStyles from '../patient/Patient.module.css'
import { useLoad } from '../patient/useLoad.ts'
import PlanActions from '../plan/PlanActions.tsx'
import { useAppContext } from '../useAppContext.ts'
import DoneSupplies from './DoneSupplies.tsx'
import styles from './Supplies.module.css'
import SupplyDetail from './SupplyDetail.tsx'
import SupplyForm from './SupplyForm.tsx'
import SupplyRow from './SupplyRow.tsx'

const ADD_LABEL = 'Adicionar item'
// Outra pessoa chegou antes: a lista se acerta e diz o que houve.
const STALE = ['already_claimed', 'item_closed']

type Step = (supply: Supply) => Promise<unknown>
type Undoable = { supply: Supply; message: string }

// A lista do que falta na casa do paciente (spec 13).
export default function SuppliesPage() {
  const { patient, user } = useAppContext()
  const load = useCallback(() => getSupplies(patient.id), [patient.id])
  const { data, failed, reload } = useLoad(load)
  const [form, setForm] = useState<{ supply?: Supply } | null>(null)
  const [openId, setOpenId] = useState<string | null>(null)
  const [notice, setNotice] = useState('')
  const [undoable, setUndoable] = useState<Undoable | null>(null)
  const waiting = data?.filter(({ status }) => status !== 'done') ?? []
  const done = data?.filter(({ status }) => status === 'done') ?? []
  const open = waiting.find(({ id }) => id === openId)

  useSyncChange(() => void reload())
  useTabReturn(() => void reload())

  const act = useAction(
    async (step: Step, supply: Supply, undoMessage?: string) => {
      setNotice('')
      setUndoable(null)
      try {
        await step(supply)
        setOpenId(null)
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

  return (
    <div className={`${patientStyles.page} ${styles.page}`}>
      <PageHead
        title="Reposição"
        addLabel={ADD_LABEL}
        onAdd={() => setForm({})}
      />
      <InlineNotice message={notice} />
      {!open && <FormError message={act.error} />}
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
      {!failed && data && waiting.length === 0 && (
        <StatusMessage kind="empty" message="Nada faltando." />
      )}
      {!failed && waiting.length > 0 && (
        <ul className={styles.list}>
          {waiting.map((supply) => (
            <SupplyRow
              key={supply.id}
              supply={supply}
              userId={user.id}
              busy={act.pending}
              onOpen={() => {
                act.reset()
                setOpenId(supply.id)
              }}
              onAct={() =>
                supply.status === 'claimed' ? complete(supply) : claim(supply)
              }
            />
          ))}
        </ul>
      )}
      {!failed && <DoneSupplies supplies={done} />}

      <Sheet
        open={open !== undefined}
        title={open?.title ?? ''}
        onClose={() => setOpenId(null)}
      >
        {open && (
          <SupplyDetail
            key={open.id}
            supply={open}
            busy={act.pending}
            error={act.error}
            onComplete={() => complete(open)}
            onRelease={() => act.run(releaseSupply, open)}
            onRemove={() => act.run(removeSupply, open)}
            onEdit={() => {
              setOpenId(null)
              setForm({ supply: open })
            }}
          />
        )}
      </Sheet>
      <Sheet
        open={form !== null}
        size="form"
        title={form?.supply ? 'Editar item' : 'Novo item'}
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
