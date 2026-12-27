import { useState } from 'react'
import type { Claim, Supply } from '../../../api/supplies.ts'
import FormError from '../../../components/FormError.tsx'
import { useIsDesktop } from '../../../hooks/useIsDesktop.ts'
import { formatMoment } from '../../../utils/date.ts'
import detailStyles from '../plan/ItemDetail.module.css'
import { useAppContext } from '../useAppContext.ts'
import styles from './Supplies.module.css'
import { whoOf } from './who.ts'

type SupplyDetailProps = {
  supply: Supply
  busy: boolean
  error: string
  onClaim: () => void
  onComplete: () => void
  onRelease: () => void
  onEdit: () => void
  onRemove: () => void
}

// Os campos do item, quem pediu e quem assumiu, e as ações: comprar, receber
// sem ninguém ter assumido, soltar, editar e remover.
export default function SupplyDetail({
  supply,
  busy,
  error,
  onClaim,
  onComplete,
  onRelease,
  onEdit,
  onRemove,
}: SupplyDetailProps) {
  const { patient, user } = useAppContext()
  const isDesktop = useIsDesktop()
  const [removing, setRemoving] = useState(false)
  const { createdBy, claimedBy, status } = supply
  // Só quem pediu e o responsável mudam o item.
  const canChange = createdBy.id === user.id || patient.role === 'responsible'
  const mine = status === 'claimed' && claimedBy?.id === user.id
  // No celular, receber o que outra pessoa assumiu e agir sobre o que ainda não
  // foi enviado é na linha da lista; no computador, só aqui.
  const canReceive = mine || (isDesktop && status === 'claimed')
  const hasActions =
    isDesktop || (!supply.unsent && (status === 'open' || mine || canChange))
  const stamp = ({ at, ...person }: Claim) =>
    `${whoOf(person, user.id)}, ${formatMoment(at, patient.timeZone)}`
  const asked = stamp({ ...createdBy, at: supply.createdAt })
  const facts = [
    ['Quantidade', supply.quantity],
    ['Observação', supply.notes],
    [
      'Pedido por',
      createdBy.via === 'assistant' ? `${asked}, via assistente` : asked,
    ],
    ['Vai comprar', status === 'claimed' && claimedBy && stamp(claimedBy)],
  ].filter((fact): fact is [string, string] => Boolean(fact[1]))

  return (
    <div className={detailStyles.detail}>
      {supply.urgent && <p className={styles.urgent}>Urgente</p>}
      <dl className={detailStyles.facts}>
        {facts.map(([label, value]) => (
          <div key={label}>
            <dt>{label}</dt>
            <dd>{value}</dd>
          </div>
        ))}
      </dl>
      {supply.unsent && (
        <p className={detailStyles.summary}>Aguardando envio.</p>
      )}
      {hasActions && (
        <div className={detailStyles.actions}>
          <FormError message={error} />
          {status === 'open' && (
            <button
              type="button"
              className="button"
              disabled={busy}
              onClick={onClaim}
            >
              Eu compro
            </button>
          )}
          {status === 'open' && (
            <button
              type="button"
              className="button button-secondary"
              disabled={busy}
              onClick={onComplete}
            >
              Chegou
            </button>
          )}
          {canReceive && (
            <button
              type="button"
              className="button"
              disabled={busy}
              onClick={onComplete}
            >
              Chegou
            </button>
          )}
          {mine && !supply.unsent && (
            <button
              type="button"
              className="button button-secondary"
              disabled={busy}
              onClick={onRelease}
            >
              Não vou conseguir
            </button>
          )}
          {canChange && !supply.unsent && (
            <>
              <button
                type="button"
                className="button button-secondary"
                onClick={onEdit}
              >
                Editar
              </button>
              <button
                type="button"
                className={`text-action ${detailStyles.delete}`}
                disabled={busy}
                onClick={() => (removing ? onRemove() : setRemoving(true))}
              >
                {removing ? `Confirmar: remover ${supply.title}` : 'Remover'}
              </button>
            </>
          )}
        </div>
      )}
    </div>
  )
}
