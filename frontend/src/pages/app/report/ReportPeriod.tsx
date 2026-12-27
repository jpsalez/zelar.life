import { type ReactNode, useEffect, useRef, useState } from 'react'
import { useNavigate } from 'react-router'
import { loadPatients } from '../../../api/care.ts'
import { hasCode } from '../../../api/http.ts'
import {
  generateReport,
  getReport,
  type ReportType,
} from '../../../api/reports.ts'
import Segmented from '../../../components/Segmented.tsx'
import StatusMessage from '../../../components/StatusMessage.tsx'
import { addDays, parseISODate, todayISO } from '../../../utils/date.ts'
import CheckRow from '../patient/CheckRow.tsx'
import patientStyles from '../patient/Patient.module.css'
import FormField from '../schedule/FormField.tsx'
import { useAppContext } from '../useAppContext.ts'
import GenerationFailure from './GenerationFailure.tsx'
import { formatPeriod } from './labels.ts'
import styles from './Report.module.css'

const MAX_DAYS = 90

type Length = '7' | '30' | 'custom'

export type Attempt = { withoutAi: boolean; allowIncomplete: boolean }

// Vazio quando o período vale.
function periodError(from: string, to: string, today: string) {
  if (!from || !to) return 'Escolha as duas datas.'
  const days =
    (parseISODate(to).getTime() - parseISODate(from).getTime()) / 864e5
  if (days < 0 || days >= MAX_DAYS || to > today) {
    return `Escolha um período de até ${MAX_DAYS} dias, sem data futura.`
  }
  return ''
}

type ReportPeriodProps = {
  type: ReportType
  onSaved?: () => void
  children: ReactNode // a escolha do tipo, que some enquanto o relatório é montado
}

export default function ReportPeriod({
  type,
  onSaved,
  children,
}: ReportPeriodProps) {
  const { patient } = useAppContext()
  const navigate = useNavigate()
  const today = todayISO()
  const [length, setLength] = useState<Length>('7')
  const [custom, setCustom] = useState({ from: addDays(today, -6), to: today })
  const [wantsAi, setWantsAi] = useState(true)
  const [running, setRunning] = useState<Attempt | null>(null)
  const [failure, setFailure] = useState<{
    type: ReportType
    attempt: Attempt
    error: unknown
  } | null>(null)
  const request = useRef<AbortController>(null)
  const sentId = useRef('')
  // Cancelado tarde demais: o relatório já estava gravado.
  const [savedAnyway, setSavedAnyway] = useState(false)
  // Quem saiu da tela não é levado ao relatório; ele fica na lista.
  const onScreen = useRef(true)

  useEffect(() => {
    onScreen.current = true
    return () => {
      onScreen.current = false
    }
  }, [])

  const { from, to } =
    length === 'custom'
      ? custom
      : { from: addDays(today, 1 - Number(length)), to: today }
  const invalid = periodError(from, to, today)
  const withoutAi = patient.assistantOff || !wantsAi

  async function generate(attempt: Attempt) {
    const controller = new AbortController()
    request.current = controller
    setFailure(null)
    setSavedAnyway(false)
    setRunning(attempt)
    try {
      const report = await generateReport(
        patient.id,
        { type, from, to, ...attempt },
        controller.signal,
        (id) => {
          sentId.current = id
        },
      )
      onSaved?.()
      if (onScreen.current) navigate(`/relatorio/${report.id}`)
    } catch (error) {
      if (controller.signal.aborted) return
      // O papel mudou durante a geração.
      if (hasCode(error, 'conflict')) void loadPatients()
      setFailure({ type, attempt, error })
    } finally {
      if (request.current === controller) setRunning(null)
    }
  }

  function cancel() {
    request.current?.abort()
    setRunning(null)
    // Não achar é o normal: nada foi gravado.
    getReport(sentId.current).then(
      () => {
        setSavedAnyway(true)
        onSaved?.()
      },
      () => {},
    )
  }

  if (running) {
    return (
      <div className={styles.sheet}>
        <StatusMessage kind="loading" message="Montando o relatório…" />
        {!running.withoutAi && (
          <p className={patientStyles.soft}>
            Com o texto por IA, pode levar até um minuto e meio.
          </p>
        )}
        <button
          type="button"
          className="button button-secondary"
          onClick={cancel}
        >
          Cancelar
        </button>
      </div>
    )
  }

  return (
    <div className={styles.sheet}>
      {children}
      <h3>Período</h3>
      <Segmented<Length>
        label="Período"
        options={[
          { value: '7', label: '7 dias' },
          { value: '30', label: '30 dias' },
          { value: 'custom', label: 'Escolher datas' },
        ]}
        value={length}
        onChange={(next) => {
          setFailure(null)
          setLength(next)
        }}
      />
      {length === 'custom' && (
        <div className={styles.dates}>
          {(['from', 'to'] as const).map((field) => (
            <FormField key={field} label={field === 'from' ? 'De' : 'Até'}>
              <input
                type="date"
                max={today}
                value={custom[field]}
                onChange={(event) => {
                  setFailure(null)
                  setCustom({ ...custom, [field]: event.target.value })
                }}
              />
            </FormField>
          ))}
        </div>
      )}
      <p className={patientStyles.soft}>{invalid || formatPeriod(from, to)}</p>
      {patient.assistantOff ? (
        <p className={patientStyles.soft}>
          O texto por IA está desligado. O relatório sai só com os dados.
        </p>
      ) : (
        <CheckRow
          title="Com texto escrito por IA"
          checked={wantsAi}
          onChange={setWantsAi}
        />
      )}
      {failure?.type === type && (
        <GenerationFailure
          error={failure.error}
          attempt={failure.attempt}
          onRetry={generate}
        />
      )}
      {savedAnyway && (
        <p role="status">O relatório já foi gerado e está na lista.</p>
      )}
      <button
        type="button"
        className="button"
        disabled={invalid !== ''}
        onClick={() => generate({ withoutAi, allowIncomplete: false })}
      >
        Gerar
      </button>
      {!withoutAi && (
        <p className={`${patientStyles.soft} ${styles.center}`}>
          Pode levar até um minuto e meio.
        </p>
      )}
    </div>
  )
}
