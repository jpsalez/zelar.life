import { errorMessage, hasCode } from '../../../api/http.ts'
import FormError from '../../../components/FormError.tsx'
import patientStyles from '../patient/Patient.module.css'
import type { Attempt } from './ReportPeriod.tsx'

type GenerationFailureProps = {
  error: unknown
  attempt: Attempt // o que foi pedido
  onRetry: (attempt: Attempt) => void
}

// O erro da geração com a saída que ele tem.
export default function GenerationFailure({
  error,
  attempt,
  onRetry,
}: GenerationFailureProps) {
  const aiDown = hasCode(error, 'ai_unavailable')

  return (
    <>
      <FormError
        message={
          aiDown
            ? 'O texto por IA não está disponível agora.'
            : errorMessage(error)
        }
      />
      {aiDown && (
        <div className={patientStyles.rowActions}>
          <button
            type="button"
            className="button button-secondary"
            onClick={() => onRetry({ ...attempt, withoutAi: true })}
          >
            Gerar só com os dados
          </button>
          <button
            type="button"
            className={patientStyles.textButton}
            onClick={() => onRetry(attempt)}
          >
            Tentar de novo
          </button>
        </div>
      )}
      {hasCode(error, 'few_records') && (
        <button
          type="button"
          className="button button-secondary"
          onClick={() => onRetry({ ...attempt, allowIncomplete: true })}
        >
          Gerar mesmo assim
        </button>
      )}
    </>
  )
}
