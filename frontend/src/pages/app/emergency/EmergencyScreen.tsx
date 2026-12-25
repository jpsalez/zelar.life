import { Copy, MessageSquare, Phone } from 'lucide-react'
import { useEffect, useRef, useState } from 'react'
import {
  type EmergencySheetData,
  getEmergencySheet,
} from '../../../api/emergency.ts'
import { formatClock } from '../../../utils/date.ts'
import EmergencyRecord from './EmergencyRecord.tsx'
import styles from './EmergencyScreen.module.css'
import type { EmergencyState } from './useEmergency.ts'

const COPIED_MS = 3000

// A mensagem já escrita aos contatos; a pessoa confirma no app de mensagens.
function smsLink(patientName: string, sheet?: EmergencySheetData | null) {
  const phones = sheet?.contacts.map(({ phone }) => phone).join(',') ?? ''
  const address = sheet?.address ? ` Endereço: ${sheet.address}.` : ''
  const text = `Emergência com ${patientName}. Preciso de ajuda agora.${address}`
  return `sms:${phones}?body=${encodeURIComponent(text)}`
}

type EmergencyScreenProps = { patientName: string; state: EmergencyState }

// Tela cheia vermelha. Esc não a fecha.
export default function EmergencyScreen({
  patientName,
  state: { emergency, expanded, respond, close, collapse },
}: EmergencyScreenProps) {
  const dialog = useRef<HTMLDialogElement>(null)
  const [loaded, setLoaded] = useState<{
    patientId: string
    data: EmergencySheetData
  } | null>(null)
  const call = useRef<HTMLAnchorElement>(null)
  const [copied, setCopied] = useState(false)
  const patientId = emergency?.patientId

  // O foco inicial é no 192 (spec 10); o `autoFocus` do React não vale em link.
  function show() {
    dialog.current?.showModal()
    call.current?.focus()
  }

  useEffect(() => {
    const element = dialog.current
    if (!element) return
    if (expanded && !element.open) show()
    if (!expanded && element.open) element.close()
  }, [expanded])

  useEffect(() => {
    if (!patientId) return
    // Sem a ficha, o 192 e os botões continuam na tela.
    getEmergencySheet(patientId).then(
      (data) => setLoaded({ patientId, data }),
      () => {},
    )
  }, [patientId])

  useEffect(() => {
    if (!copied) return
    const timer = setTimeout(() => setCopied(false), COPIED_MS)
    return () => clearTimeout(timer)
  }, [copied])

  const record = loaded?.patientId === patientId ? loaded?.data : null
  const pending = respond.pending || close.pending
  // Quem disparou vê só o essencial; o resto é para quem recebe.
  const mine = Boolean(emergency?.isMine)
  const canResolve = Boolean(emergency?.canClose)

  return (
    <dialog
      ref={dialog}
      className={styles.screen}
      aria-labelledby="emergency-title"
      onCancel={(event) => event.preventDefault()}
      // O "voltar" do Android fecha mesmo com o `cancel` impedido: reabre.
      onClose={() => expanded && show()}
      onKeyDown={(event) => event.key === 'Escape' && event.preventDefault()}
    >
      {emergency && (
        <div className={styles.content}>
          <div className={styles.info}>
            <h2 id="emergency-title">{patientName} está passando mal</h2>
            <p>
              {emergency.reason} às {formatClock(new Date(emergency.startedAt))}
            </p>
            {emergency.unsent && (
              <p role="status">
                Sem internet. A família só recebe o aviso do app quando a
                conexão voltar.
              </p>
            )}
            <h3>Endereço para informar ao 192</h3>
            {record && !record.address && (
              <p>Endereço não cadastrado. Peça ao responsável.</p>
            )}
            {record?.address && (
              <p className={styles.address}>{record.address}</p>
            )}
            {/* Fora de contexto seguro (IP na rede local) não há `clipboard`. */}
            {!mine && record?.address && navigator.clipboard && (
              <button
                type="button"
                className={styles.outline}
                onClick={() =>
                  navigator.clipboard
                    .writeText(record.address)
                    .then(() => setCopied(true))
                }
              >
                <Copy size={20} aria-hidden />
                <span role="status">
                  {copied ? 'Endereço copiado' : 'Copiar'}
                </span>
              </button>
            )}
          </div>

          <div className={styles.actions}>
            <a ref={call} href="tel:192" className={styles.call}>
              <Phone size={24} aria-hidden />
              Ligar 192
            </a>
            {emergency.unsent && (
              <a href={smsLink(patientName, record)} className={styles.outline}>
                <MessageSquare size={22} aria-hidden />
                Enviar SMS
              </a>
            )}
            {emergency.canRespond && (
              <div className={styles.pair}>
                <button
                  type="button"
                  className={styles.outline}
                  disabled={pending}
                  onClick={() => respond.run('coming')}
                >
                  Estou indo
                </button>
                <button
                  type="button"
                  className={styles.outline}
                  disabled={pending}
                  onClick={() => respond.run('seen')}
                >
                  Estou vendo
                </button>
              </div>
            )}
            {emergency.canMarkMistake && (
              <div className={canResolve ? styles.pair : styles.actions}>
                {canResolve && (
                  <button
                    type="button"
                    className={styles.outline}
                    disabled={pending}
                    onClick={() => close.run('resolved')}
                  >
                    Resolvida
                  </button>
                )}
                <button
                  type="button"
                  className={styles.outline}
                  disabled={pending}
                  onClick={() => close.run('mistake')}
                >
                  Foi engano
                </button>
              </div>
            )}
            <p role="alert">{respond.error || close.error}</p>
            {(mine || emergency.responders.length > 0) && (
              <button type="button" className={styles.back} onClick={collapse}>
                Voltar ao app
              </button>
            )}
            {!mine && record && <EmergencyRecord {...record} />}
            <p>O app não aciona socorro sozinho. Ligue 192.</p>
          </div>
        </div>
      )}
    </dialog>
  )
}
