import { useEffect, useState } from 'react'
import { Link, useLocation } from 'react-router'
import type { Handoff } from '../../../api/handoff.ts'
import Segmented from '../../../components/Segmented.tsx'
import PageHead from '../patient/PageHead.tsx'
import patientStyles from '../patient/Patient.module.css'
import { useAppContext } from '../useAppContext.ts'
import CurrentHandoff from './CurrentHandoff.tsx'
import { forgetDraft, unsentDrafts } from './drafts.ts'
import styles from './Handoff.module.css'
import HandoffHistory from './HandoffHistory.tsx'
import OverdueShifts from './OverdueShifts.tsx'
import UnsentText from './UnsentText.tsx'

type View = 'current' | 'history'

type Sent = { message: string; unsentNote?: string }

export default function HandoffPage() {
  const { patient, shift, activeShift, refreshShift } = useAppContext()
  const [view, setView] = useState<View>('current')
  const [sent, setSent] = useState<Sent | null>(null)
  // Sobe quando o responsável encerra o turno de alguém.
  const [closed, setClosed] = useState(0)
  // Sobe quando a pessoa descarta o que não foi enviado.
  const [, setDiscarded] = useState(0)
  // Cada vinda à página ("Encerrar turno" no menu) volta para o próprio turno.
  const { key } = useLocation()
  const [seenKey, setSeenKey] = useState(key)
  if (key !== seenKey) {
    setSeenKey(key)
    setView('current')
  }
  // O turno pode ter sido encerrado em outro lugar.
  useEffect(() => refreshShift(), [refreshShift])

  // O reenvio de um encerramento fica com o recado da primeira vez.
  function handleSent(handoff: Handoff | null, note: string) {
    if (handoff && note && handoff.note !== note) {
      const kept = handoff.note ? 'com o recado anterior' : 'sem o recado'
      return setSent({
        message: `O turno foi encerrado ${kept}.`,
        unsentNote: note,
      })
    }
    setSent({
      message: `Turno encerrado. A passagem foi para ${handoff?.to ?? 'o responsável'}.`,
    })
  }

  return (
    <div className={`${patientStyles.page} ${styles.page}`}>
      <PageHead title="Passagem de turno" />
      {shift && (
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
      {!shift && sent && !sent.unsentNote && (
        <p role="status">{sent.message}</p>
      )}
      {sent?.unsentNote && (
        <UnsentText
          message={sent.message}
          text={sent.unsentNote}
          onDismiss={() => setSent(null)}
        />
      )}
      {unsentDrafts(patient.id, activeShift?.id).map(({ shiftId, text }) => (
        <UnsentText
          key={shiftId}
          message="Este turno já tinha sido encerrado. O recado não foi enviado."
          text={text}
          onDismiss={() => {
            forgetDraft(shiftId)
            setDiscarded((count) => count + 1)
          }}
        />
      ))}
      {!shift && !sent && (
        <Link to="/pacientes" className={patientStyles.soft}>
          Você não está em turno.
        </Link>
      )}
      {shift && view === 'current' ? (
        <CurrentHandoff onSent={handleSent} />
      ) : (
        <>
          {patient.role === 'responsible' && (
            <OverdueShifts onClosed={() => setClosed((count) => count + 1)} />
          )}
          <HandoffHistory key={closed} />
        </>
      )}
    </div>
  )
}
