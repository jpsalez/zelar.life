import { useState } from 'react'
import { hasCode } from '../../../api/http.ts'
import {
  createLink,
  getReport,
  type Report,
  revokeLink,
} from '../../../api/reports.ts'
import FormError from '../../../components/FormError.tsx'
import Sheet from '../../../components/Sheet.tsx'
import { useAction } from '../../../hooks/useAction.ts'
import { formatMoment, isPast } from '../../../utils/date.ts'
import patientStyles from '../patient/Patient.module.css'
import dialogStyles from '../plan/DialogForm.module.css'
import styles from './Report.module.css'
import type { SaveReport } from './ReportView.tsx'

type ShareLinkProps = {
  report: Report
  onSave: SaveReport
  // Busca o relatório de novo e diz por que a tela mudou.
  onStale: (reason: string) => Promise<void>
}

// O link de 7 dias: abre o PDF sem entrar no app.
export default function ShareLink({ report, onSave, onStale }: ShareLinkProps) {
  const [copied, setCopied] = useState('')
  const [revoking, setRevoking] = useState(false)
  const create = useAction(async () => {
    setCopied('')
    try {
      await onSave(() => createLink(report.id))
    } catch (error) {
      if (!hasCode(error, 'review_required')) throw error
      await onStale((error as Error).message)
    }
  })
  const revoke = useAction(async () => {
    await onSave(() => revokeLink(report.id))
    setRevoking(false)
  })
  // Vencido com a tela aberta, ele não é mais oferecido.
  const link =
    report.link && !isPast(report.link.expiresAt) ? report.link : null

  // Copia já, enquanto vale o toque, e confere se o link ainda é o gravado:
  // ele pode ter caído em outra aba.
  async function copy(url: string) {
    try {
      await navigator.clipboard.writeText(url)
    } catch {
      return setCopied('Não deu para copiar. Selecione o link.')
    }
    const saved = await getReport(report.id).catch(() => null)
    const gone = saved && saved.link?.url !== url
    if (gone) return onStale('Este link não vale mais.')
    setCopied('Link copiado.')
  }

  if (!link) {
    return (
      <>
        <button
          type="button"
          className="button button-secondary"
          disabled={create.pending}
          onClick={create.run}
        >
          Criar link de 7 dias
        </button>
        <FormError message={create.error} />
      </>
    )
  }

  return (
    <>
      <p className={styles.url}>{link.url}</p>
      <p className={patientStyles.soft}>
        Vale até {formatMoment(link.expiresAt)}. Quem tiver o link abre sem
        senha.
      </p>
      <div className={patientStyles.rowActions}>
        {/* Fora de contexto seguro não há `clipboard`. */}
        {navigator.clipboard && (
          <button
            type="button"
            className="button button-secondary"
            onClick={() => copy(link.url)}
          >
            Copiar link
          </button>
        )}
        <button
          type="button"
          className={patientStyles.textButton}
          onClick={() => setRevoking(true)}
        >
          Cancelar link
        </button>
      </div>
      <p role="status">{copied}</p>
      <Sheet
        open={revoking}
        size="dialog"
        title="Cancelar o link?"
        onClose={() => setRevoking(false)}
      >
        <div className={dialogStyles.dialog}>
          <p className={dialogStyles.text}>
            Quem recebeu não consegue mais abrir.
          </p>
          <FormError message={revoke.error} />
          <div className={dialogStyles.actions}>
            <button
              type="button"
              className="button button-secondary"
              onClick={() => setRevoking(false)}
            >
              Voltar
            </button>
            <button
              type="button"
              className="button"
              disabled={revoke.pending}
              onClick={revoke.run}
            >
              Cancelar link
            </button>
          </div>
        </div>
      </Sheet>
    </>
  )
}
