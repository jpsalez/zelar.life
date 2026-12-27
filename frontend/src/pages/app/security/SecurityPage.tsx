import { useState } from 'react'
import {
  disableTwoFactor,
  getTwoFactor,
  renewRecoveryCodes,
} from '../../../api/twoFactor.ts'
import StatusMessage from '../../../components/StatusMessage.tsx'
import patientStyles from '../patient/Patient.module.css'
import { useLoad } from '../patient/useLoad.ts'
import EnableTwoFactor from './EnableTwoFactor.tsx'
import ProofForm from './ProofForm.tsx'
import RecoveryCodes from './RecoveryCodes.tsx'
import styles from './Security.module.css'
import TwoFactorSummary from './TwoFactorSummary.tsx'

type View = 'summary' | 'enabling' | 'disabling' | 'renewing'

// A segurança da conta: a verificação em duas etapas.
export default function SecurityPage() {
  const { data: status, failed, reload } = useLoad(getTwoFactor)
  const [view, setView] = useState<View>('summary')
  // Os códigos de recuperação recém-gerados, até a pessoa dizer que guardou.
  const [codes, setCodes] = useState<string[] | null>(null)
  const cancel = () => setView('summary')

  async function finish(recoveryCodes: string[] | null = null) {
    setCodes(recoveryCodes)
    setView('summary')
    await reload()
  }

  function content() {
    if (codes) {
      return <RecoveryCodes codes={codes} onDone={() => setCodes(null)} />
    }
    if (!status) {
      return failed ? (
        <StatusMessage
          kind="error"
          message="Não foi possível carregar. Verifique a conexão."
          onRetry={reload}
        />
      ) : (
        <StatusMessage kind="loading" message="Carregando…" />
      )
    }
    if (view === 'enabling') {
      return <EnableTwoFactor onEnabled={finish} onCancel={cancel} />
    }
    if (view === 'disabling') {
      return (
        <ProofForm
          title="Desativar a verificação em duas etapas"
          explanation="A conta volta a abrir só com a senha, e as outras sessões são encerradas."
          submitLabel="Desativar"
          onSubmit={async (proof) => {
            await disableTwoFactor(proof)
            await finish()
          }}
          onCancel={cancel}
        />
      )
    }
    if (view === 'renewing') {
      return (
        <ProofForm
          title="Gerar novos códigos de recuperação"
          explanation="Os códigos anteriores deixam de valer."
          submitLabel="Gerar códigos"
          onSubmit={async (proof) => finish(await renewRecoveryCodes(proof))}
          onCancel={cancel}
        />
      )
    }
    return (
      <TwoFactorSummary
        status={status}
        onEnable={() => setView('enabling')}
        onDisable={() => setView('disabling')}
        onRenewCodes={() => setView('renewing')}
      />
    )
  }

  return (
    <div className={`${patientStyles.page} ${patientStyles.centered}`}>
      <header className={patientStyles.head}>
        <h1>Segurança</h1>
      </header>
      <section className={styles.section} aria-labelledby="two-factor-title">
        <h2 id="two-factor-title" className="label">
          Verificação em duas etapas
        </h2>
        {content()}
      </section>
    </div>
  )
}
