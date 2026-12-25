import { useState } from 'react'
import { type ReportBlock, setAccounts } from '../../../api/reports.ts'
import InlineNotice from '../../../components/InlineNotice.tsx'
import Sheet from '../../../components/Sheet.tsx'
import patientStyles from '../patient/Patient.module.css'
import PlanSection from '../plan/PlanSection.tsx'
import AccountPicker from './AccountPicker.tsx'
import { formatWhen } from './labels.ts'
import styles from './Report.module.css'
import type { EditingProps } from './ReportView.tsx'
import { useSave } from './useSave.ts'

// Os relatos marcados entram como foram escritos; só dá para marcar e desmarcar.
export default function SensitiveAccounts({
  block,
  report,
  onSave,
  warning,
}: EditingProps & { block: ReportBlock }) {
  const [choosing, setChoosing] = useState(false)
  const { conflict, save, clearConflict } = useSave(onSave)

  return (
    <>
      <PlanSection
        title={block.title}
        action={
          <button
            type="button"
            className={patientStyles.textButton}
            onClick={() => {
              clearConflict()
              setChoosing(true)
            }}
          >
            Escolher
          </button>
        }
      >
        {block.quotes.length === 0 && (
          <li className={patientStyles.value}>Nada marcado.</li>
        )}
        {block.quotes.map((quote) => (
          <li key={quote.sources[0]} className={patientStyles.value}>
            <p className={styles.wrap}>{quote.text}</p>
            <span>
              {quote.by}, {formatWhen(quote.at)}
              {quote.involved && ` · Envolvidos: ${quote.involved}`}
            </span>
          </li>
        ))}
      </PlanSection>
      <Sheet
        open={choosing}
        title="Assuntos delicados"
        onClose={() => setChoosing(false)}
      >
        {choosing && (
          <div className={styles.sheet}>
            <InlineNotice message={conflict} />
            <InlineNotice message={warning} />
            <AccountPicker
              key={report.version}
              reportId={report.id}
              marked={report.noteIds}
              onSubmit={async (ids) => {
                if (await save(() => setAccounts(report, ids))) {
                  setChoosing(false)
                }
              }}
            />
          </div>
        )}
      </Sheet>
    </>
  )
}
