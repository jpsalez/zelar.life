import { useEffect, useState } from 'react'
import { getUnread, type Summary } from '../../api/care.ts'
import { getTasks } from '../../api/records.ts'
import { isOpen, scheduledOf } from './tasks/recordData.ts'
import { todayISO } from '../../utils/date.ts'

// "Pendentes" e "atrasados" saem das tarefas de hoje, para os números do atalho
// baterem com a tela Tarefas.
export function useSummary(patientId: string) {
  const [counts, setCounts] = useState({ pending: 0, late: 0 })
  const [version, setVersion] = useState(0)

  useEffect(() => {
    let cancelled = false
    getTasks(patientId, todayISO()).then((items) => {
      if (cancelled) return
      const open = scheduledOf(items).filter(isOpen)
      const late = open.filter(({ status }) => status === 'late').length
      setCounts({ pending: open.length - late, late })
    })
    return () => {
      cancelled = true
    }
  }, [patientId, version])

  const summary: Summary = { ...counts, unread: getUnread(patientId) }
  return { summary, refresh: () => setVersion((current) => current + 1) }
}
