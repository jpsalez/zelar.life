import InlineNotice from '../../../components/InlineNotice.tsx'
import { useAction } from '../../../hooks/useAction.ts'
import { enablePush, usePushState } from '../../../offline/push.ts'
import styles from './Inbox.module.css'

// Só aparece enquanto este aparelho não recebe os avisos com o app fechado.
export default function PushLine() {
  const state = usePushState()
  const enable = useAction(enablePush)

  if (state === 'hidden' || state === 'on') return null
  if (state === 'install') {
    return (
      <p className={styles.soft}>
        Para receber avisos no iPhone, toque em Compartilhar e em Adicionar à
        Tela de Início.
      </p>
    )
  }
  if (state === 'denied') {
    return (
      <p className={styles.soft}>
        Os avisos estão bloqueados no navegador deste aparelho.
      </p>
    )
  }
  return (
    <>
      <p className={styles.push}>
        Receber avisos neste aparelho
        <button
          type="button"
          className="text-action"
          disabled={enable.pending}
          onClick={enable.run}
        >
          Ativar
        </button>
      </p>
      <InlineNotice message={enable.error} />
    </>
  )
}
