import { Copy } from 'lucide-react'
import { useState } from 'react'
import styles from './Assistant.module.css'

type InvitationLinkProps = { code: string; emailed?: boolean }

// O link do convite criado pelo Assistente: o código só aparece agora.
export default function InvitationLink({ code, emailed }: InvitationLinkProps) {
  const [copied, setCopied] = useState('')
  const link = `${location.origin}/convite/${code}`

  return (
    <section className={styles.card}>
      {emailed && <p>O convite vai por e-mail. Se não chegar, mande o link:</p>}
      <p className={styles.quote}>{link}</p>
      <div className={styles.actions}>
        {/* Fora de contexto seguro não há `clipboard`. */}
        {navigator.clipboard && (
          <button
            type="button"
            className="button button-secondary"
            onClick={() =>
              navigator.clipboard
                .writeText(link)
                .then(() => setCopied('Link copiado.'))
            }
          >
            <Copy size={20} aria-hidden />
            Copiar link
          </button>
        )}
        <p role="status">{copied}</p>
      </div>
    </section>
  )
}
