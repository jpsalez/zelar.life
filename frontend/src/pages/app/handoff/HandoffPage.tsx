import { useEffect, useState } from 'react'
import { Link, useLocation, useNavigate } from 'react-router'
import type { Handoff } from '../../../api/handoff.ts'
import Segmented from '../../../components/Segmented.tsx'
import { useIsDesktop } from '../../../hooks/useIsDesktop.ts'
import PageHead from '../patient/PageHead.tsx'
import patientStyles from '../patient/Patient.module.css'
import PlanActions from '../plan/PlanActions.tsx'
import { useAppContext } from '../useAppContext.ts'
import ClosedShift from './ClosedShift.tsx'
import CurrentHandoff from './CurrentHandoff.tsx'
import { forgetDraft, unsentDrafts, useEndedDrafts } from './drafts.ts'
import styles from './Handoff.module.css'
import HandoffHistory from './HandoffHistory.tsx'
import OverdueShifts from './OverdueShifts.tsx'
import UnsentText from './UnsentText.tsx'

type View = 'current' | 'history'

// O turno encerrado ou, se as observações ficaram de fora, o texto para copiar.
type Sent =
  | { handoff: Handoff | null; queuedAt?: string }
  | { message: string; unsentNote: string }

export default function HandoffPage() {
  const { patient, shift, activeShift, refreshShift } = useAppContext()
  const navigate = useNavigate()
  const isDesktop = useIsDesktop()
  const [view, setView] = useState<View>('current')
  const [sent, setSent] = useState<Sent | null>(null)
  // Sobe quando o responsável encerra o turno de alguém.
  const [closed, setClosed] = useState(0)
  // Sobe quando a pessoa descarta o que não foi enviado.
  const [, setDiscarded] = useState(0)
  useEndedDrafts()
  // Cada vinda à página ("Encerrar turno" no menu) volta para o próprio turno.
  const { key } = useLocation()
  const [seenKey, setSeenKey] = useState(key)
  if (key !== seenKey) {
    setSeenKey(key)
    setView('current')
  }
  // O turno pode ter sido encerrado em outro lugar.
  useEffect(() => refreshShift(), [refreshShift])

  // O reenvio de um encerramento fica com as observações da primeira vez.
  function handleSent(
    handoff: Handoff | null,
    note: string,
    queuedAt?: string,
  ) {
    if (handoff && note && handoff.note !== note) {
      const kept = handoff.note
        ? 'com as observações anteriores'
        : 'sem as observações'
      return setSent({
        message: `O turno foi encerrado ${kept}.`,
        unsentNote: note,
      })
    }
    setSent({ handoff, queuedAt })
  }

  const showCurrent = shift !== null && !isDesktop && view === 'current'
  const overdue = patient.role === 'responsible' && (
    <OverdueShifts onClosed={() => setClosed((count) => count + 1)} />
  )

  return (
    <div className={patientStyles.page}>
      <PageHead title="Passagem de turno" />
      {shift && !isDesktop && (
        <Segmented<View>
          label="Passagem"
          options={[
            { value: 'current', label: 'Seu turno' },
            { value: 'history', label: 'Anteriores' },
          ]}
          value={view}
          onChange={setView}
        />
      )}
      {sent && 'handoff' in sent && (
        <ClosedShift
          handoff={sent.handoff}
          queuedAt={sent.queuedAt}
          onDone={() => {
            setSent(null)
            navigate('/assistente')
          }}
        />
      )}
      {sent && 'unsentNote' in sent && (
        <UnsentText
          message={sent.message}
          text={sent.unsentNote}
          onDismiss={() => setSent(null)}
        />
      )}
      {unsentDrafts(patient.id, activeShift?.id).map(({ shiftId, text }) => (
        <UnsentText
          key={shiftId}
          message="Este turno já tinha sido encerrado. As observações não foram enviadas."
          text={text}
          onDismiss={() => {
            forgetDraft(shiftId)
            setDiscarded((count) => count + 1)
          }}
        />
      ))}
      {/* Em turno, o "Falar" acompanha o botão da passagem. */}
      {!showCurrent && <PlanActions />}
      {!shift && !sent && !isDesktop && (
        <Link to="/pacientes" className={patientStyles.soft}>
          Você não está em turno.
        </Link>
      )}
      {showCurrent ? (
        <div className={styles.stack}>
          <CurrentHandoff onSent={handleSent} />
        </div>
      ) : (
        <div className={`${styles.stack} ${styles.fill}`}>
          {overdue}
          <HandoffHistory
            // No computador, "Encerrar turno" volta para o próprio turno.
            key={isDesktop ? `${closed}:${key}:${shift !== null}` : closed}
            sideBySide={isDesktop}
            current={
              isDesktop && shift && <CurrentHandoff onSent={handleSent} />
            }
          />
        </div>
      )}
    </div>
  )
}
