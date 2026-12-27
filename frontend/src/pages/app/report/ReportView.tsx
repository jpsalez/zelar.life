import { useState } from 'react'
import { conflictOf } from '../../../api/http.ts'
import { getReport, type Report } from '../../../api/reports.ts'
import InlineNotice from '../../../components/InlineNotice.tsx'
import { useIsDesktop } from '../../../hooks/useIsDesktop.ts'
import { formatMoment } from '../../../utils/date.ts'
import patientStyles from '../patient/Patient.module.css'
import DoctorQuestions from './DoctorQuestions.tsx'
import { formatPeriod, typeLabel } from './labels.ts'
import styles from './Report.module.css'
import ReportReady from './ReportReady.tsx'
import ReportSection from './ReportSection.tsx'
import ReviewPanel from './ReviewPanel.tsx'
import SensitiveAccounts from './SensitiveAccounts.tsx'

// Grava uma mudança; `false` quando o relatório mudou em outro lugar e a tela
// passou a mostrar o que está gravado.
export type SaveReport = (change: () => Promise<Report>) => Promise<boolean>

export type EditingProps = {
  report: Report
  onSave: SaveReport
  warning: string // o que a pessoa perde se mudar algo
}

type ReportViewProps = {
  report: Report
  onChange: (report: Report) => void
}

const list = (values: string[]) => values.join(', ') || 'nada informado'

function editWarning({ link, reviewedAt }: Report) {
  if (link) {
    return 'Se mudar algo, a conferência é desfeita e o link enviado deixa de funcionar.'
  }
  return reviewedAt ? 'Se mudar algo, a conferência é desfeita.' : ''
}

export default function ReportView({ report, onChange }: ReportViewProps) {
  const isDesktop = useIsDesktop()
  const save: SaveReport = async (change) => {
    try {
      onChange(await change())
      return true
    } catch (error) {
      const conflict = conflictOf<Report>(error)
      if (!conflict) throw error
      onChange(conflict.current)
      return false
    }
  }

  // Por que a tela mudou sozinha: a conferência ou o link caiu em outro lugar.
  const [stale, setStale] = useState('')
  // A tela "Relatório pronto" é só de quem acabou de conferir.
  const [justReviewed, setJustReviewed] = useState(false)

  async function showSaved(reason: string) {
    await save(() => getReport(report.id))
    setStale(reason)
  }

  const delivery = {
    report,
    onSave: save,
    stale,
    onStale: showSaved,
    onClearStale: () => setStale(''),
  }
  if (justReviewed && report.reviewedAt) {
    return <ReportReady {...delivery} onRead={() => setJustReviewed(false)} />
  }

  const editing: EditingProps = {
    report,
    onSave: save,
    warning: editWarning(report),
  }
  const { header } = report
  const aside = ['questions', 'sensitive']

  return (
    <>
      <header className={styles.reportHead}>
        <h1 aria-level={isDesktop ? 2 : 1}>{typeLabel(report.type)}</h1>
        <p className={styles.period}>{formatPeriod(report.from, report.to)}</p>
        <p className={patientStyles.soft}>
          {header.name}, {header.age} anos. Gerado por {report.generatedBy},{' '}
          {formatMoment(report.generatedAt)}
          <br />
          Condições: {list(header.conditions)}
          <br />
          Alergias: {list(header.allergies)}
        </p>
      </header>
      {report.incomplete && <InlineNotice message="Relatório incompleto" />}
      {!report.withoutAi && !report.reviewedAt && (
        <div className={styles.aiNotice}>
          <InlineNotice message="Feito por IA. Leia antes de mandar." />
        </div>
      )}
      <div className={styles.columns}>
        <div className={styles.column}>
          {report.blocks
            .filter(({ key }) => !aside.includes(key))
            .map((block) => (
              <ReportSection key={block.key} block={block} {...editing} />
            ))}
        </div>
        <div className={styles.aside}>
          {report.blocks
            .filter(({ key }) => aside.includes(key))
            .map((block) =>
              block.key === 'questions' ? (
                <DoctorQuestions
                  key={block.key}
                  title={block.title}
                  {...editing}
                />
              ) : (
                <SensitiveAccounts key={block.key} block={block} {...editing} />
              ),
            )}
          <p className={patientStyles.soft}>
            Este relatório não é um laudo e não substitui a avaliação de um
            profissional de saúde.
          </p>
          <ReviewPanel {...delivery} onReviewed={() => setJustReviewed(true)} />
        </div>
      </div>
    </>
  )
}
