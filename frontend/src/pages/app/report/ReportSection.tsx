import { ChevronRight } from 'lucide-react'
import { useState } from 'react'
import {
  changeSentence,
  type ReportBlock,
  type ReportSentence,
} from '../../../api/reports.ts'
import FormError from '../../../components/FormError.tsx'
import InlineNotice from '../../../components/InlineNotice.tsx'
import Sheet from '../../../components/Sheet.tsx'
import UndoToast from '../../../components/UndoToast.tsx'
import { useAction } from '../../../hooks/useAction.ts'
import patientStyles from '../patient/Patient.module.css'
import rowStyles from '../plan/PlanRow.module.css'
import PlanSection from '../plan/PlanSection.tsx'
import { formatWhen } from './labels.ts'
import RemovedSentences from './RemovedSentences.tsx'
import styles from './Report.module.css'
import type { EditingProps } from './ReportView.tsx'
import SentenceDetail from './SentenceDetail.tsx'
import { useSave } from './useSave.ts'
import VitalsChart from './VitalsChart.tsx'

type ReportSectionProps = EditingProps & { block: ReportBlock }

export default function ReportSection({
  block,
  ...editing
}: ReportSectionProps) {
  const { report, onSave } = editing
  const [openId, setOpenId] = useState('')
  // A frase recém-tirada, enquanto o "Desfazer" está à vista.
  const [removedId, setRemovedId] = useState('')
  const { conflict, save, clearConflict } = useSave(onSave)
  // As contagens zeradas saem só da tela; o PDF lista todas.
  const facts = block.facts.filter(({ value }) => value !== '0')
  const kept = block.sentences.filter(({ removed }) => !removed)
  const removed = block.sentences.filter(({ removed }) => removed)
  const open = block.sentences.find(({ id }) => id === openId)
  const empty = [
    block.sentences,
    facts,
    block.charts,
    block.items,
    block.quotes,
  ].every((content) => content.length === 0)

  const setRemoved = useAction(
    async ({ id }: ReportSentence, value: boolean) => {
      const saved = await save(() =>
        changeSentence(report, id, { removed: value }),
      )
      if (!saved) return setRemovedId('')
      setOpenId('')
      setRemovedId(value ? id : '')
    },
  )
  const justRemoved = removed.find(({ id }) => id === removedId)

  return (
    <>
      <PlanSection title={block.title}>
        {kept.map((sentence) => (
          <li key={sentence.id}>
            <button
              type="button"
              className={rowStyles.row}
              onClick={() => {
                clearConflict()
                setOpenId(sentence.id)
              }}
            >
              <span className={`${rowStyles.text} ${styles.wrap}`}>
                {sentence.text}
                {sentence.editedBy && (
                  <span className={rowStyles.line}>
                    Editada por {sentence.editedBy}
                  </span>
                )}
              </span>
              <ChevronRight
                size={22}
                aria-hidden
                className={rowStyles.chevron}
              />
            </button>
          </li>
        ))}
        {(empty || (block.sentences.length > 0 && kept.length === 0)) && (
          <li className={patientStyles.value}>Sem registros neste período.</li>
        )}
        {facts.map((fact) => (
          <li key={fact.label} className={styles.fact}>
            <span>{fact.label}</span>
            <strong>{fact.value}</strong>
          </li>
        ))}
        {block.charts.map((chart) => (
          <li key={chart.measure} className={patientStyles.value}>
            <VitalsChart chart={chart} />
          </li>
        ))}
        {block.items.length > 0 && (
          <li>
            <details className={styles.details}>
              <summary>Registros · {block.items.length}</summary>
              <ul>
                {block.items.map((item, index) => (
                  <li key={index}>
                    {item.text}
                    <small>
                      {formatWhen(item.at)} · {item.by}
                    </small>
                  </li>
                ))}
              </ul>
            </details>
          </li>
        )}
        {removed.length > 0 && (
          <li>
            <RemovedSentences
              sentences={removed}
              restoring={setRemoved.pending}
              onRestore={(sentence) => setRemoved.run(sentence, false)}
            />
          </li>
        )}
        {!open && (conflict || setRemoved.error) && (
          <li className={patientStyles.value}>
            <InlineNotice message={conflict} />
            <FormError message={setRemoved.error} />
          </li>
        )}
      </PlanSection>
      <Sheet
        open={open !== undefined}
        title="De onde veio"
        onClose={() => setOpenId('')}
      >
        {open && (
          <SentenceDetail
            key={open.id}
            sentence={open}
            removeError={setRemoved.error}
            removeConflict={conflict}
            removing={setRemoved.pending}
            onRemove={() => setRemoved.run(open, true)}
            {...editing}
          />
        )}
      </Sheet>
      {justRemoved && (
        <UndoToast
          key={justRemoved.id}
          message="Frase tirada."
          onUndo={() => setRemoved.run(justRemoved, false)}
          onExpire={() => setRemovedId('')}
        />
      )}
    </>
  )
}
