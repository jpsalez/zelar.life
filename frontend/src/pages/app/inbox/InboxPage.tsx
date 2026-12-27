import { Check } from 'lucide-react'
import { useEffect, useRef, useState } from 'react'
import { getInbox, type InboxItem, markAllRead } from '../../../api/inbox.ts'
import FormError from '../../../components/FormError.tsx'
import Segmented from '../../../components/Segmented.tsx'
import StatusMessage from '../../../components/StatusMessage.tsx'
import { useAction } from '../../../hooks/useAction.ts'
import { useIsDesktop } from '../../../hooks/useIsDesktop.ts'
import { dayName, toISODate } from '../../../utils/date.ts'
import AssistantBar from '../assistant/AssistantBar.tsx'
import PageHead from '../patient/PageHead.tsx'
import patientStyles from '../patient/Patient.module.css'
import { useLoad } from '../patient/useLoad.ts'
import { useAppContext } from '../useAppContext.ts'
import styles from './Inbox.module.css'
import InboxList, { type InboxSection } from './InboxList.tsx'
import { openGroups } from './items.ts'
import PushLine from './PushLine.tsx'

type View = 'pending' | 'history'

const loadInbox = () => getInbox('all')

// Do mais novo para o mais antigo, um grupo por dia no fuso do paciente.
function byDay(items: InboxItem[], zone?: string) {
  const sections = new Map<string, InboxItem[]>()
  for (const item of items.toSorted((a, b) =>
    b.happenedAt.localeCompare(a.happenedAt),
  )) {
    const title = dayName(toISODate(new Date(item.happenedAt), zone), zone)
    sections.set(title, [...(sections.get(title) ?? []), item])
  }
  return [...sections].map(([title, items]): InboxSection => ({ title, items }))
}

export default function InboxPage() {
  const { patient, patients, pendingCount, selectPatient, refreshSummary } =
    useAppContext()
  const isDesktop = useIsDesktop()
  const [view, setView] = useState<View>('pending')
  const { data, failed, reload } = useLoad(loadInbox)
  const readAll = useAction(async () => {
    await markAllRead(patient.id)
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

  const items = openGroups(data ?? [])
  // A emergência aberta aparece seja de quem for.
  const isHere = ({ patientId, kind }: InboxItem) =>
    patientId === patient.id || kind === 'emergency'
  const pending = items.filter((item) => item.pending && isHere(item))
  const history = items.filter(
    (item) => !item.pending && item.patientId === patient.id,
  )
  const elsewhere = patients
    .map(({ id, name }) => ({
      id,
      name,
      count: (data ?? [])
        .filter(
          (item) => item.patientId === id && item.pending && !isHere(item),
        )
        .reduce((total, item) => total + (item.children?.length ?? 1), 0),
    }))
    .filter(({ count }) => count > 0)

  const days = byDay(history, patient.timeZone)
  const others = elsewhere.map(({ id, name, count }) => (
    <p key={id} className={styles.elsewhere}>
      {name} tem {count} {count === 1 ? 'aviso' : 'avisos'}
      <button
        type="button"
        className="text-action"
        aria-label={`Ver os avisos de ${name}`}
        onClick={() => selectPatient(id)}
      >
        Ver
      </button>
    </p>
  ))
  // A API não marca como lido o que ainda pede resposta.
  const readAllButton = history.some(({ read }) => !read) && (
    <button
      type="button"
      className={`text-action ${isDesktop ? '' : styles.readAll}`}
      disabled={readAll.pending}
      onClick={readAll.run}
    >
      Marcar tudo como lido
    </button>
  )

  const phoneSections =
    view === 'history' ? days : pending.length ? [{ items: pending }] : []

  function content() {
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

    // Uma lista só: primeiro o que pede resposta, depois o que já passou.
    if (isDesktop) {
      return (
        <InboxList
          sections={[
            {
              title: 'Para resolver',
              items: pending,
              footer: (
                <>
                  {pending.length === 0 && (
                    <p className={`${styles.soft} ${styles.none}`}>
                      Nada para resolver.
                    </p>
                  )}
                  {others}
                </>
              ),
            },
            ...days,
          ]}
          onChanged={reload}
          sideBySide
        />
      )
    }

    return (
      <InboxList
        sections={phoneSections}
        onChanged={reload}
        header={view === 'history' && readAllButton}
      >
        {view === 'pending' && pending.length === 0 && (
          <div className={styles.empty} role="status">
            <Check size={32} aria-hidden />
            <strong>Nada para resolver</strong>
            <p>Se algo precisar de você, aparece aqui.</p>
          </div>
        )}
        {view === 'history' && history.length === 0 && (
          <StatusMessage kind="empty" message="Nada no histórico." />
        )}
        {view === 'pending' && others}
      </InboxList>
    )
  }

  return (
    <div className={`${patientStyles.page} ${styles.page}`}>
      <PageHead title="Avisos">{isDesktop && readAllButton}</PageHead>
      {!isDesktop && (
        <Segmented<View>
          label="Avisos"
          options={[
            { value: 'pending', label: 'Para resolver' },
            { value: 'history', label: 'Histórico' },
          ]}
          value={view}
          onChange={setView}
        />
      )}
      <PushLine />
      <FormError message={readAll.error} />
      {content()}
      <AssistantBar />
    </div>
  )
}
