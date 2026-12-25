import { useState } from 'react'
import { Outlet } from 'react-router'
import UndoToast from '../../../components/UndoToast.tsx'
import { useSyncChange } from '../../../offline/useOffline.ts'
import RecordSheet from '../records/RecordSheet.tsx'
import { useAppContext } from '../useAppContext.ts'
import ContextPanel from './ContextPanel.tsx'
import styles from './DayLayout.module.css'
import type { DayContext } from './useDay.ts'
import { useDayRecording } from './useDayRecording.ts'

// Moldura das telas do dia (Tarefas): a tela à esquerda e, à direita,
// o painel de contexto do paciente. Aqui mora o registro, para o "Registrar"
// do painel e o das telas serem o mesmo. O `data-day` é lido pelo CSS do
// AppLayout, que esconde a barra do topo no computador.
export default function DayLayout() {
  const { patient, today, refreshSummary, raiseEmergency } = useAppContext()
  const [date, setDate] = useState(today)
  const [revision, setRevision] = useState(0)
  const refresh = () => setRevision((current) => current + 1)
  const recording = useDayRecording(
    patient.id,
    () => {
      refreshSummary()
      refresh()
    },
    raiseEmergency,
  )
  useSyncChange(refresh)

  const context: DayContext = {
    patient,
    today,
    date,
    setDate,
    revision,
    recording: {
      canRecord: date === today,
      error: recording.error,
      open: recording.open,
      openRecord: recording.openRecord,
      skip: recording.skip,
      check: recording.check,
      chooseType: recording.chooseType,
    },
  }

  return (
    <div className={styles.day} data-day>
      <ContextPanel
        locked={recording.locked}
        onDone={recording.check}
        onSkip={recording.skip}
      />
      <div className={styles.center}>
        <div className={styles.inner}>
          <Outlet context={context} />
        </div>
      </div>
      {recording.last && (
        <UndoToast
          key={recording.last.id}
          message={recording.last.message}
          onUndo={recording.undo}
          onExpire={recording.forgetLast}
        />
      )}
      <RecordSheet
        selection={recording.selection}
        choosingType={recording.choosingType}
        onSelectType={recording.selectType}
        onChangeStep={recording.changeStep}
        onClose={recording.close}
        onSubmit={recording.save}
      />
    </div>
  )
}
