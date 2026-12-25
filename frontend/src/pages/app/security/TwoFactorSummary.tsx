import { ShieldCheck, ShieldOff } from 'lucide-react'
import type { TwoFactorStatus } from '../../../api/twoFactor.ts'
import InlineNotice from '../../../components/InlineNotice.tsx'
import { useOnline } from '../../../offline/useOffline.ts'
import styles from './Security.module.css'

type TwoFactorSummaryProps = {
  status: TwoFactorStatus
  onEnable: () => void
  onDisable: () => void
  onRenewCodes: () => void
}

const ENABLED =
  'Para entrar, além da senha, você digita um código do aplicativo autenticador.'
const DISABLED =
  'Com ela, entrar pede a senha e um código do aplicativo autenticador do seu celular. Quem descobrir só a senha não entra.'

const codesLeft = (left: number) =>
  left === 1
    ? 'Resta 1 código de recuperação.'
    : `Restam ${left} códigos de recuperação.`

// Como está a verificação em duas etapas e o que dá para fazer. Nada daqui
// entra na fila do aparelho: sem internet, só avisa.
export default function TwoFactorSummary({
  status: { enabled, recoveryCodesLeft },
  onEnable,
  onDisable,
  onRenewCodes,
}: TwoFactorSummaryProps) {
  const online = useOnline()
  const Icon = enabled ? ShieldCheck : ShieldOff

  return (
    <div className={styles.step}>
      <p className={styles.state}>
        <Icon aria-hidden size={22} />
        {enabled ? 'Ativada' : 'Desativada'}
      </p>
      <p>{enabled ? `${ENABLED} ${codesLeft(recoveryCodesLeft)}` : DISABLED}</p>
      <InlineNotice
        message={online ? '' : 'Precisa de internet para mudar isto.'}
      />
      <div className={styles.actions}>
        {enabled ? (
          <>
            <button
              type="button"
              className="button button-secondary"
              disabled={!online}
              onClick={onRenewCodes}
            >
              Gerar novos códigos
            </button>
            <button
              type="button"
              className="button button-secondary"
              disabled={!online}
              onClick={onDisable}
            >
              Desativar
            </button>
          </>
        ) : (
          <button
            type="button"
            className="button"
            disabled={!online}
            onClick={onEnable}
          >
            Ativar
          </button>
        )}
      </div>
    </div>
  )
}
