import { LogOut, Send, ShieldCheck } from 'lucide-react'
import { useId } from 'react'
import { Link } from 'react-router'
import { type User } from '../../api/auth.ts'
import Avatar from '../../components/Avatar.tsx'
import { initials } from '../../utils/initials.ts'
import styles from './AccountMenu.module.css'
import PushSwitch from './PushSwitch.tsx'
import ShiftControl from './ShiftControl.tsx'
import type { Shift } from './useAppContext.ts'

type AccountMenuProps = {
  user: User
  shift: Shift | null
  shiftElsewhere: string | null
  onStartShift: () => void
  onEndShift: () => void
  onNavigate: () => void
  onSignOut: () => void
}

// Quem está usando o app e o turno; o menu tem "Iniciar/Encerrar turno",
// os avisos neste aparelho, "Envios" (a caixa de saída), "Segurança"
// (verificação em duas etapas) e "Sair".
export default function AccountMenu({
  user,
  shift,
  shiftElsewhere,
  onStartShift,
  onEndShift,
  onNavigate,
  onSignOut,
}: AccountMenuProps) {
  const menuId = useId()

  return (
    <div className={styles.account}>
      <button
        type="button"
        popoverTarget={menuId}
        className={styles.trigger}
        aria-label={`Conta de ${user.name}`}
      >
        <Avatar label={initials(user.name)} className={styles.avatar} />
        <span className={styles.text}>
          {user.name}
          <small>
            {shift && `Em turno desde ${shift.startedAt}`}
            {shiftElsewhere && `Em turno com ${shiftElsewhere}`}
            {!shift && !shiftElsewhere && 'Fora de turno'}
          </small>
        </span>
      </button>
      <div id={menuId} popover="auto" className={styles.menu}>
        <ShiftControl
          started={shift !== null}
          elsewhere={shiftElsewhere}
          onClick={shift ? onEndShift : onStartShift}
          className={styles.shift}
        />
        <PushSwitch />
        <Link to="/envios" className={styles.signOut} onClick={onNavigate}>
          <Send size={20} aria-hidden />
          Envios
        </Link>
        <Link to="/seguranca" className={styles.signOut} onClick={onNavigate}>
          <ShieldCheck size={20} aria-hidden />
          Segurança
        </Link>
        <button type="button" className={styles.signOut} onClick={onSignOut}>
          <LogOut size={20} aria-hidden />
          Sair
        </button>
      </div>
    </div>
  )
}
