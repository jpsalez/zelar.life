import { Bell, BellOff } from 'lucide-react'
import { useAction } from '../../hooks/useAction.ts'
import { disablePush, enablePush, usePushState } from '../../offline/push.ts'
import styles from './AccountMenu.module.css'

// O interruptor das notificações, para quem já deu a permissão.
export default function PushSwitch() {
  const state = usePushState()
  const on = state === 'on'
  const toggle = useAction(on ? disablePush : enablePush)

  if (state !== 'on' && state !== 'off') return null

  const Icon = on ? Bell : BellOff
  return (
    <button
      type="button"
      role="switch"
      aria-checked={on}
      className={styles.signOut}
      disabled={toggle.pending}
      onClick={toggle.run}
    >
      <Icon size={20} aria-hidden />
      <span>
        Avisos no aparelho
        <small aria-hidden>
          {toggle.error || (on ? 'Ligados' : 'Desligados')}
        </small>
      </span>
    </button>
  )
}
