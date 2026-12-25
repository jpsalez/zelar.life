import { useState } from 'react'
import InlineNotice from '../../../components/InlineNotice.tsx'
import styles from './Security.module.css'

const COPY_NOTICES = {
  copied: 'Códigos copiados.',
  failed: 'Não deu para copiar. Anote os códigos.',
}

type RecoveryCodesProps = { codes: string[]; onDone: () => void }

// Os códigos de recuperação, mostrados uma vez só: o servidor guarda apenas o
// suficiente para conferi-los.
export default function RecoveryCodes({ codes, onDone }: RecoveryCodesProps) {
  const [copy, setCopy] = useState<keyof typeof COPY_NOTICES | null>(null)

  // Sem HTTPS o navegador nem oferece a área de transferência.
  async function copyCodes() {
    try {
      await navigator.clipboard.writeText(codes.join('\n'))
      setCopy('copied')
    } catch {
      setCopy('failed')
    }
  }

  return (
    <div className={styles.step}>
      <h2>Guarde os códigos de recuperação</h2>
      <p>
        Cada um vale uma vez e entra no lugar do código do aplicativo, se você
        ficar sem o celular. Eles não aparecem de novo: anote ou copie agora e
        guarde fora deste aparelho.
      </p>
      <ul className={styles.codes}>
        {codes.map((code) => (
          <li key={code}>{code}</li>
        ))}
      </ul>
      <p className={styles.soft}>
        Sem o celular e sem os códigos, não há como entrar na conta.
      </p>
      <InlineNotice
        done={copy === 'copied'}
        message={copy ? COPY_NOTICES[copy] : ''}
      />
      <div className={styles.actions}>
        <button type="button" className="button" onClick={onDone}>
          Guardei os códigos
        </button>
        <button
          type="button"
          className="button button-secondary"
          onClick={copyCodes}
        >
          Copiar
        </button>
      </div>
    </div>
  )
}
