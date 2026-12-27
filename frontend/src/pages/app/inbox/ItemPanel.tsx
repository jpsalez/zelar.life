import type { InboxAction, InboxItem } from '../../../api/inbox.ts'
import FormError from '../../../components/FormError.tsx'
import { useIsDesktop } from '../../../hooks/useIsDesktop.ts'
import { formatMoment } from '../../../utils/date.ts'
import { SCREENS } from '../navigation.ts'
import { useAppContext } from '../useAppContext.ts'
import styles from './Inbox.module.css'
import InboxDetail from './InboxDetail.tsx'
import { destinationOf, hasDetail, opensSomething } from './items.ts'
import { ACTION_LABELS } from './kinds.ts'
import ItemChildren from './ItemChildren.tsx'
import RequestWarnings from './RequestWarnings.tsx'

type ItemPanelProps = {
  item: InboxItem
  busy: boolean
  error: string
  onAct: (item: InboxItem, action: InboxAction, text?: string) => void
}

// Tudo de um aviso, com todas as ações: a folha ou o lado direito.
export default function ItemPanel({
  item,
  busy,
  error,
  onAct,
}: ItemPanelProps) {
  const { patients } = useAppContext()
  const zone = patients.find(({ id }) => id === item.patientId)?.timeZone
  const isDesktop = useIsDesktop()
  const isEmergency = item.kind === 'emergency'
  // A resposta tem o próprio formulário, e o que já está à vista não se "vê".
  const actions = item.actions.filter(
    (action) => action !== 'reply' && !(action === 'view' && hasDetail(item)),
  )
  if (actions.length === 0 && !hasDetail(item) && opensSomething(item)) {
    actions.push('view')
  }

  // No computador o botão diz a tela que abre.
  const screen = Object.values(SCREENS).find(
    ({ to }) => to === destinationOf(item).split('?')[0],
  )
  const viewLabel =
    isDesktop && screen
      ? `Abrir ${screen.label}`
      : item.pending
        ? 'Resolver'
        : ACTION_LABELS.view

  return (
    <div className={styles.panel}>
      {hasDetail(item) ? (
        <InboxDetail
          item={item}
          busy={busy}
          error={error}
          onReply={(text) => onAct(item, 'reply', text)}
        />
      ) : (
        <>
          {item.children ? (
            <ItemChildren items={item.children} zone={zone} />
          ) : (
            <>
              <p className={styles.soft}>
                {formatMoment(item.happenedAt, zone)}
              </p>
              <p className={styles.description}>{item.detail}</p>
            </>
          )}
        </>
      )}
      {item.requestId && item.pending && (
        <RequestWarnings requestId={item.requestId} />
      )}
      {item.outcome && <p className={styles.status}>{item.outcome}</p>}
      {!item.actions.includes('reply') && <FormError message={error} />}
      {(actions.length > 0 || isEmergency) && (
        <div className={styles.actions}>
          {isEmergency && (
            <a href="tel:192" className="button">
              Ligar 192
            </a>
          )}
          {actions.map((action, index) => (
            <button
              key={action}
              type="button"
              className={`button ${index > 0 || isEmergency ? 'button-secondary' : ''}`}
              disabled={busy}
              onClick={() => onAct(item, action)}
            >
              {action === 'view' ? viewLabel : ACTION_LABELS[action]}
            </button>
          ))}
        </div>
      )}
    </div>
  )
}
