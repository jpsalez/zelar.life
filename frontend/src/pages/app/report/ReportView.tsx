import { conflictOf } from '../../../api/http.ts'
import type { Report } from '../../../api/reports.ts'
import InlineNotice from '../../../components/InlineNotice.tsx'
import { formatMoment } from '../../../utils/date.ts'
import patientStyles from '../patient/Patient.module.css'
import DoctorQuestions from './DoctorQuestions.tsx'
import { formatPeriod, typeLabel } from './labels.ts'
import styles from './Report.module.css'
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

  const editing: EditingProps = {
    report,
    onSave: save,
    warning: editWarning(report),
  }
  const { header } = report

  return (
    <>
      <header>
        <h1>{typeLabel(report.type)}</h1>
        <p className={patientStyles.fullName}>
          {header.name}, {header.age} anos
        </p>
        <p className={patientStyles.soft}>
          Condições: {list(header.conditions)}
          <br />
          Alergias: {list(header.allergies)}
          <br />
          {formatPeriod(report.from, report.to)} · gerado por{' '}
          {report.generatedBy}, {formatMoment(report.generatedAt)}
        </p>
      </header>
      {report.incomplete && <InlineNotice message="Relatório incompleto" />}
      {!report.withoutAi && !report.reviewedAt && (
        <InlineNotice message="Feito por IA. Confira antes de baixar." />
      )}
      <div>
        {report.blocks.map((block) => {
          if (block.key === 'questions') {
            return (
              <DoctorQuestions
                key={block.key}
                title={block.title}
                {...editing}
              />
            )
          }
          if (block.key === 'sensitive') {
            return (
              <SensitiveAccounts key={block.key} block={block} {...editing} />
            )
          }
          return <ReportSection key={block.key} block={block} {...editing} />
        })}
      </div>
      <p className={styles.disclaimer}>
        Este relatório não é um laudo e não substitui a avaliação de um
        profissional de saúde.
      </p>
      <ReviewPanel {...editing} />
    </>
  )
}
