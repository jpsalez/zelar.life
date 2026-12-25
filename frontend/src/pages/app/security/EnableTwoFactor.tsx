import { useState } from 'react'
import {
  enableTwoFactor,
  setUpTwoFactor,
  type TwoFactorSetup,
} from '../../../api/twoFactor.ts'
import CodeField from '../../../components/CodeField.tsx'
import FormError from '../../../components/FormError.tsx'
import PasswordField from '../../../components/PasswordField.tsx'
import { useFormSubmit } from '../../../hooks/useFormSubmit.ts'
import QrCode from './QrCode.tsx'
import styles from './Security.module.css'

type EnableTwoFactorProps = {
  onEnabled: (recoveryCodes: string[]) => void
  onCancel: () => void
}

// Ativar: a senha, depois o QR (ou a chave) e o primeiro código do aplicativo.
// Só vale depois desse código.
export default function EnableTwoFactor({
  onEnabled,
  onCancel,
}: EnableTwoFactorProps) {
  const [setup, setSetup] = useState<TwoFactorSetup | null>(null)
  const start = useFormSubmit(async (form) =>
    setSetup(await setUpTwoFactor(String(form.get('password')))),
  )
  const confirm = useFormSubmit(async (form) =>
    onEnabled(await enableTwoFactor(String(form.get('code')))),
  )
  const { handleSubmit, error, pending } = setup ? confirm : start

  return (
    <form className={styles.step} onSubmit={handleSubmit}>
      <h2>Ativar a verificação em duas etapas</h2>
      {setup ? (
        <>
          <p>
            1. No aplicativo autenticador (Google Authenticator, Authy ou
            outro), leia o QR ou digite a chave.
          </p>
          <QrCode text={setup.uri} label="QR para o aplicativo autenticador" />
          <p className={styles.key}>
            <span className="label">Chave</span>
            <code>{setup.secret.match(/.{4}/g)?.join(' ')}</code>
          </p>
          <p>2. Digite o código de 6 dígitos que o aplicativo mostra.</p>
          <CodeField key="code" inputMode="numeric" autoFocus />
        </>
      ) : (
        <>
          <p>Para começar, confirme que é você.</p>
          <PasswordField
            key="password"
            name="password"
            autoComplete="current-password"
            required
          />
        </>
      )}
      <FormError message={error} />
      <div className={styles.actions}>
        <button className="button" disabled={pending}>
          {setup ? 'Ativar' : 'Continuar'}
        </button>
        <button
          type="button"
          className="button button-secondary"
          disabled={pending}
          onClick={onCancel}
        >
          Cancelar
        </button>
      </div>
    </form>
  )
}
