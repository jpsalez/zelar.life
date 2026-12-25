import { useState } from 'react'
import { setQuestions } from '../../../api/reports.ts'
import FormError from '../../../components/FormError.tsx'
import InlineNotice from '../../../components/InlineNotice.tsx'
import Sheet from '../../../components/Sheet.tsx'
import { useAction } from '../../../hooks/useAction.ts'
import patientStyles from '../patient/Patient.module.css'
import PlanRow from '../plan/PlanRow.tsx'
import PlanSection from '../plan/PlanSection.tsx'
import styles from './Report.module.css'
import type { EditingProps } from './ReportView.tsx'
import TextForm from './TextForm.tsx'
import { useSave } from './useSave.ts'

const MAX_QUESTIONS = 20
const MAX_LENGTH = 300

// Escritas por pessoas, nunca pela IA.
export default function DoctorQuestions({
  title,
  report,
  onSave,
  warning,
}: EditingProps & { title: string }) {
  const { questions } = report
  // A pergunta aberta (posição -1: nova). A posição vale enquanto o texto
  // bate; se outra aba mexeu na lista, procura pelo texto.
  const [open, setOpen] = useState<{ text: string; position: number } | null>(
    null,
  )
  const index =
    open && questions[open.position] === open.text
      ? open.position
      : questions.indexOf(open?.text ?? '')
  const isNew = index < 0
  const { conflict, save: saveReport, clearConflict } = useSave(onSave)

  function show(text: string, position: number) {
    clearConflict()
    setOpen({ text, position })
  }

  async function save(next: string[]) {
    if (await saveReport(() => setQuestions(report, next))) setOpen(null)
  }
  const remove = useAction(() =>
    save(questions.filter((_, position) => position !== index)),
  )

  return (
    <>
      <PlanSection
        title={title}
        action={
          questions.length < MAX_QUESTIONS && (
            <button
              type="button"
              className={patientStyles.textButton}
              onClick={() => show('', -1)}
            >
              Adicionar pergunta
            </button>
          )
        }
      >
        {questions.length === 0 && (
          <li className={patientStyles.value}>Nenhuma pergunta anotada.</li>
        )}
        {questions.map((question, position) => (
          <PlanRow
            key={position}
            title={question}
            lines={[]}
            onOpen={() => show(question, position)}
          />
        ))}
      </PlanSection>
      <Sheet
        open={open !== null}
        title={isNew ? 'Nova pergunta' : 'Pergunta'}
        onClose={() => setOpen(null)}
      >
        {open !== null && (
          <div className={styles.sheet}>
            <InlineNotice message={conflict} />
            <InlineNotice message={warning} />
            <TextForm
              label="Pergunta"
              initial={open.text}
              maxLength={MAX_LENGTH}
              onSubmit={(text) =>
                save(
                  isNew
                    ? [...questions, text]
                    : questions.map((question, position) =>
                        position === index ? text : question,
                      ),
                )
              }
            />
            <FormError message={remove.error} />
            {!isNew && (
              <button
                type="button"
                className={patientStyles.textButton}
                disabled={remove.pending}
                onClick={remove.run}
              >
                Tirar pergunta
              </button>
            )}
          </div>
        )}
      </Sheet>
    </>
  )
}
