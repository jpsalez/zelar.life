import { useCallback, useState } from 'react'
import { type Account, listAccounts } from '../../../api/accounts.ts'
import type { InboxItem } from '../../../api/inbox.ts'
import { listQuestions, type Question } from '../../../api/questions.ts'
import FormError from '../../../components/FormError.tsx'
import StatusMessage from '../../../components/StatusMessage.tsx'
import { formatMoment } from '../../../utils/date.ts'
import { useAppContext } from '../useAppContext.ts'
import { useLoad } from '../patient/useLoad.ts'
import patientStyles from '../patient/Patient.module.css'
import styles from './Inbox.module.css'

type InboxDetailProps = {
  item: InboxItem
  busy: boolean
  error: string
  onReply: (text: string) => void
}

const MAX_LENGTH = 2000

type Content = { question?: Question; account?: Account }

// O que o aviso não carrega: a dúvida com a resposta, ou o relato.
export default function InboxDetail({
  item,
  busy,
  error,
  onReply,
}: InboxDetailProps) {
  const { patients } = useAppContext()
  const zone = patients.find(({ id }) => id === item.patientId)?.timeZone
  const [text, setText] = useState('')
  const load = useCallback(async (): Promise<Content> => {
    const isThis = ({ id }: { id: string }) => id === item.subjectId
    if (item.kind === 'private_note') {
      return { account: (await listAccounts(item.patientId)).find(isThis) }
    }
    return { question: (await listQuestions(item.patientId)).find(isThis) }
  }, [item.kind, item.patientId, item.subjectId])
  const { data, failed, reload } = useLoad(load)

  if (failed) {
    return (
      <StatusMessage
        kind="error"
        message="Não deu para abrir."
        onRetry={reload}
      />
    )
  }
  if (!data) return <StatusMessage kind="loading" message="Carregando…" />

  const { question, account } = data
  if (!question && !account) {
    return <StatusMessage kind="empty" message="Isso não existe mais." />
  }

  return (
    <div className={styles.detail}>
      {account && (
        <>
          <p className={styles.quote}>{account.text}</p>
          {account.involved && <p>Envolvidos: {account.involved}</p>}
          <p className={styles.soft}>
            {account.author}, {formatMoment(account.at, zone)}
          </p>
        </>
      )}
      {question && (
        <>
          <p className={styles.quote}>{question.text}</p>
          <p className={styles.soft}>
            {question.by}, {formatMoment(question.createdAt, zone)}
          </p>
          {question.answer && (
            <>
              <p className={styles.quote}>{question.answer.text}</p>
              <p className={styles.soft}>
                Resposta de {question.answer.by},{' '}
                {formatMoment(question.answer.at, zone)}
              </p>
            </>
          )}
        </>
      )}
      {item.actions.includes('reply') && !question?.answer && (
        <form
          className={styles.detail}
          onSubmit={(event) => {
            event.preventDefault()
            onReply(text)
          }}
        >
          <label className={styles.field}>
            <span className="label">Sua resposta</span>
            <textarea
              className={patientStyles.textArea}
              placeholder="Escreva aqui"
              rows={4}
              maxLength={MAX_LENGTH}
              required
              value={text}
              onChange={(event) => setText(event.target.value)}
            />
          </label>
          <p className={styles.soft}>
            A resposta não muda o plano de cuidados.
          </p>
          <FormError message={error} />
          <button
            className={`button ${styles.submit}`}
            disabled={busy || !text.trim()}
          >
            Responder
          </button>
        </form>
      )}
    </div>
  )
}
