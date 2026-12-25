import { useCallback, useEffect, useRef, useState } from 'react'
import type { Patient } from '../../../api/care.ts'
import {
  getInbox,
  type InboxFilter,
  type InboxItem,
  markAllRead,
} from '../../../api/inbox.ts'
import FormError from '../../../components/FormError.tsx'
import Segmented from '../../../components/Segmented.tsx'
import StatusMessage from '../../../components/StatusMessage.tsx'
import { useAction } from '../../../hooks/useAction.ts'
import { addDays, formatInstant, toISODate } from '../../../utils/date.ts'
import { useAppContext } from '../useAppContext.ts'
import PageHead from '../patient/PageHead.tsx'
import patientStyles from '../patient/Patient.module.css'
import { useLoad } from '../patient/useLoad.ts'
import styles from './Inbox.module.css'
import InboxList, { type InboxSection } from './InboxList.tsx'
import { openGroups } from './items.ts'

const EMPTY_MESSAGES: Record<InboxFilter, string> = {
  all: 'Tudo em dia.',
  pending: 'Nada em Precisa de você.',
  alerts: 'Nenhum alerta.',
}

// No fuso do paciente do aviso, como a hora que a linha mostra.
function dayTitle(iso: string, zone?: string) {
  const day = toISODate(new Date(iso), zone)
  const today = toISODate(new Date(), zone)
  if (day === today) return 'Hoje'
  if (day === addDays(today, -1)) return 'Ontem'
  return formatInstant(iso, { day: 'numeric', month: 'long' }, zone)
}

// "Precisa de você" primeiro; o resto por dia, do mais novo para o mais antigo.
function toSections(items: InboxItem[], patients: Patient[]) {
  const sections = new Map<string, InboxItem[]>()
  const rest = items
    .filter(({ pending }) => !pending)
    .sort((a, b) => b.happenedAt.localeCompare(a.happenedAt))
  for (const item of [...items.filter(({ pending }) => pending), ...rest]) {
    const zone = patients.find(({ id }) => id === item.patientId)?.timeZone
    const title = item.pending
      ? 'Precisa de você'
      : dayTitle(item.happenedAt, zone)
    sections.set(title, [...(sections.get(title) ?? []), item])
  }
  return [...sections].map(([title, items]): InboxSection => ({ title, items }))
}

type InboxContentProps = { filter: InboxFilter; patientId: string }

function InboxContent({ filter, patientId }: InboxContentProps) {
  const { patients, pendingCount, refreshSummary } = useAppContext()
  const load = useCallback(
    () => getInbox(filter, patientId).then(openGroups),
    [filter, patientId],
  )
  const { data, failed, reload } = useLoad(load)
  const readAll = useAction(async () => {
    await markAllRead(patientId)
    refreshSummary()
    await reload()
  })

  // A contagem mudou com a tela aberta: chegou ou saiu um aviso.
  const seenCount = useRef(pendingCount)
  useEffect(() => {
    if (seenCount.current === pendingCount) return
    seenCount.current = pendingCount
    void reload()
  })

  if (failed) {
    return (
      <StatusMessage
        kind="error"
        message="Não foi possível carregar seus avisos."
        onRetry={reload}
      />
    )
  }
  if (!data) return <StatusMessage kind="loading" message="Carregando…" />

  return (
    <>
      {/* A API não marca como lido o que ainda pede resposta. */}
      {data.some(({ read, pending }) => !read && !pending) && (
        <button
          type="button"
          className={`${patientStyles.textButton} ${styles.readAll}`}
          disabled={readAll.pending}
          onClick={readAll.run}
        >
          Marcar tudo como lido
        </button>
      )}
      <FormError message={readAll.error} />
      {data.length === 0 && (
        <StatusMessage kind="empty" message={EMPTY_MESSAGES[filter]} />
      )}
      <InboxList sections={toSections(data, patients)} onChanged={reload} />
    </>
  )
}

export default function InboxPage() {
  const { patients, pendingCount } = useAppContext()
  const [filter, setFilter] = useState<InboxFilter>('all')
  const [patientId, setPatientId] = useState('')

  return (
    <div className={patientStyles.page}>
      <PageHead title="Caixa de entrada" />
      <Segmented
        label="Filtro"
        options={[
          { value: 'all', label: 'Tudo' },
          {
            value: 'pending',
            label: pendingCount
              ? `Precisa de você (${pendingCount})`
              : 'Precisa de você',
          },
          { value: 'alerts', label: 'Alertas' },
        ]}
        value={filter}
        onChange={setFilter}
      />
      {patients.length > 1 && (
        <Segmented
          label="Paciente"
          options={[
            { value: '', label: 'Todos' },
            ...patients.map(({ id, name }) => ({ value: id, label: name })),
          ]}
          value={patientId}
          onChange={setPatientId}
        />
      )}
      <InboxContent
        key={`${filter}|${patientId}`}
        filter={filter}
        patientId={patientId}
      />
    </div>
  )
}
