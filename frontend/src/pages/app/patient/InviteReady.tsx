import { Check, Siren, X } from 'lucide-react'
import { useEffect, useId, useRef, useState } from 'react'
import { firstName } from '../../../api/auth.ts'
import type { Invitation } from '../../../api/people.ts'
import { useAppContext } from '../useAppContext.ts'
import { describeAbilities, formatDay } from './format.ts'
import styles from './InviteReady.module.css'

type InviteReadyProps = { invitation: Invitation; onClose: () => void }

// Tela própria do convite pronto: se o Zelar não o mandou por e-mail, falta mandar o link.
export default function InviteReady({
  invitation: { name, contact, roles, code, expiresAt, emailed },
  onClose,
}: InviteReadyProps) {
  const { patient, user, callEmergency } = useAppContext()
  const dialog = useRef<HTMLDialogElement>(null)
  const titleId = useId()
  const [copied, setCopied] = useState('')
  const link = `${location.origin}/convite/${code}`
  const message = `${firstName(user)} convidou você para ajudar no cuidado de ${patient.name} pelo Zelar: ${link}`
  const sendHref = contact.includes('@')
    ? `mailto:${contact}?subject=Convite do Zelar&body=${encodeURIComponent(message)}`
    : `https://wa.me/55${contact.replace(/\D/g, '')}?text=${encodeURIComponent(message)}`

  useEffect(() => {
    dialog.current?.showModal()
  }, [])

  return (
    <dialog
      ref={dialog}
      className={styles.screen}
      aria-labelledby={titleId}
      onClose={onClose}
    >
      <div className={styles.done}>
        <button
          type="button"
          className={styles.close}
          aria-label="Fechar"
          onClick={() => dialog.current?.close()}
        >
          <X size={22} aria-hidden />
        </button>
        <button
          type="button"
          className={styles.emergency}
          onClick={callEmergency}
        >
          <Siren size={18} aria-hidden />
          Emergência
        </button>
        <Check className={styles.check} size={44} aria-hidden />
        <h2 id={titleId}>O convite de {firstName({ name })} está pronto.</h2>
        <p>
          {emailed
            ? `Vai por e-mail para ${contact}`
            : 'Falta só mandar o link'}
        </p>
      </div>
      <dl className={`card ${styles.receipt}`}>
        <div>
          <dt>Vai poder</dt>
          <dd>{describeAbilities(roles)}</dd>
        </div>
        <div>
          <dt>Vale até</dt>
          <dd>{formatDay(expiresAt)}</dd>
        </div>
      </dl>
      <p className={styles.note}>
        {emailed && 'Se o e-mail não chegar, mande o link. '}Quando aceitar,
        aparece na equipe.
      </p>
      <p role="status" className={styles.note}>
        {copied}
      </p>
      <div className={styles.actions}>
        {!emailed && (
          <a
            href={sendHref}
            target="_blank"
            rel="noreferrer"
            className="button"
          >
            {contact.includes('@')
              ? 'Mandar por e-mail'
              : 'Mandar pelo WhatsApp'}
          </a>
        )}
        <button
          type="button"
          className="button button-secondary"
          onClick={() =>
            navigator.clipboard.writeText(link).then(
              () => setCopied('Link copiado.'),
              () => setCopied(`Não deu para copiar. O link é ${link}`),
            )
          }
        >
          Copiar link
        </button>
      </div>
    </dialog>
  )
}
