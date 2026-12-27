import { useEffect, useEffectEvent, useRef, useState } from 'react'
import { type CareRecord, getRecord, type Task } from '../../../api/records.ts'
import { toISODate } from '../../../utils/date.ts'
import { useAppContext } from '../useAppContext.ts'
import type { DayRecording } from './useDayRecording.ts'

// Quem vem de um aviso de registro chega no dia dele, com a tarefa aberta.
export function useArrivedRecord(
  recordId: string | undefined,
  tasks: Task[] | null,
  recording: DayRecording,
  setPicked: (date: string | null) => void,
) {
  const { patient, today } = useAppContext()
  const [wanted, setWanted] = useState<CareRecord | null>(null)
  const opened = useRef('')
  const dayOf = ({ taskId, at }: CareRecord) =>
    taskId?.split('|')[1] ?? toISODate(new Date(at))

  const arrive = useEffectEvent((record: CareRecord) => {
    if (record.deletedAt) return
    setPicked(dayOf(record) === today ? null : dayOf(record))
    setWanted(record)
  })
  useEffect(() => {
    // Apagado nesse meio tempo: fica a lista.
    if (recordId) getRecord(patient.id, recordId).then(arrive, () => {})
  }, [patient.id, recordId])

  const open = useEffectEvent((record: CareRecord, list: Task[]) => {
    if (opened.current === record.id) return
    if (list[0] && list[0].date !== dayOf(record)) return
    opened.current = record.id
    const task = list.find(({ id }) => id === record.taskId)
    if (task && task.kind !== 'asNeeded') recording.open(task)
    else recording.openRecord({ record })
  })
  useEffect(() => {
    if (wanted && tasks) open(wanted, tasks)
  }, [wanted, tasks])
}
