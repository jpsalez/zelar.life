import { Phone } from 'lucide-react'
import { useEffect, useRef, useState } from 'react'
import {
  type Emergency,
  type EmergencySheetData,
  getEmergencySheet,
} from '../../../api/emergency.ts'
import { formatClock } from '../../../utils/date.ts'
import EmergencyActions from './EmergencyActions.tsx'
import EmergencyAddress from './EmergencyAddress.tsx'
import EmergencyContacts from './EmergencyContacts.tsx'
import EmergencyRecord from './EmergencyRecord.tsx'
import EmergencyResponders from './EmergencyResponders.tsx'
import styles from './EmergencyScreen.module.css'
import type { EmergencyState } from './useEmergency.ts'

// A mensagem já escrita aos contatos; a pessoa confirma no app de mensagens.
function smsLink(patientName: string, sheet?: EmergencySheetData | null) {
  const phones = sheet?.contacts.map(({ phone }) => phone).join(',') ?? ''
  const address = sheet?.address ? ` Endereço: ${sheet.address}.` : ''
  const text = `Emergência com ${patientName}. Preciso de ajuda agora.${address}`
  return `sms:${phones}?body=${encodeURIComponent(text)}`
}

function title(emergency: Emergency, patientName: string) {
  if (emergency.unsent) return 'A família ainda não foi avisada.'
  if (emergency.nobodyNotified) return 'Ninguém foi avisado.'
  if (emergency.isMine) return 'Aviso enviado.'
  return `Emergência com ${patientName}.`
}

type EmergencyScreenProps = { patientName: string; state: EmergencyState }

// Tela cheia: o alerta em vermelho, o que se sabe e o que dá para fazer.
// Esc não a fecha.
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

  // Quem disparou acompanha quem já viu.
  const notified = emergency?.isMine ? emergency.notified : undefined
  const record = loaded?.patientId === patientId ? loaded?.data : null
  // O aviso do app não chegou a ninguém: quem chamar fica à mão.
  const onItsOwn = Boolean(emergency?.unsent || emergency?.nobodyNotified)

  return (
    <dialog
      ref={dialog}
      className={styles.screen}
      aria-labelledby="emergency-when emergency-title"
      onCancel={(event) => event.preventDefault()}
      // O "voltar" do Android fecha mesmo com o `cancel` impedido: reabre.
      onClose={() => expanded && show()}
      onKeyDown={(event) => event.key === 'Escape' && event.preventDefault()}
    >
      {emergency && (
        <>
          <header className={styles.alarm}>
            <p id="emergency-when">
              {emergency.isMine
                ? `Emergência com ${patientName}, `
                : `${emergency.triggeredBy} chamou às `}
              {formatClock(new Date(emergency.startedAt))}
            </p>
            <h2 id="emergency-title">{title(emergency, patientName)}</h2>
            {emergency.source !== 'button' && <p>{emergency.reason}</p>}
            {emergency.unsent && (
              <p role="status">Sem internet. O aviso sai quando voltar.</p>
            )}
            {!onItsOwn && emergency.responders.length === 0 && (
              <p>Ninguém respondeu ainda.</p>
            )}
            <p>O app não chama o socorro. Ligue você.</p>
            <a ref={call} href="tel:192" className={styles.call}>
              <Phone size={22} aria-hidden />
              Ligar 192
            </a>
          </header>

          <div className={styles.side}>
            <div className={styles.body}>
              {(emergency.responders.length > 0 ||
                Boolean(notified?.length)) && (
                <EmergencyResponders
                  responders={emergency.responders}
                  notified={notified}
                />
              )}
              {onItsOwn && record && record.contacts.length > 0 && (
                <div className="card">
                  <EmergencyContacts contacts={record.contacts} />
                </div>
              )}
              <EmergencyAddress address={record?.address} />
              {record && (
                <EmergencyRecord {...record} withContacts={!onItsOwn} />
              )}
            </div>

            <EmergencyActions
              emergency={emergency}
              smsHref={onItsOwn ? smsLink(patientName, record) : undefined}
              respond={respond}
              close={close}
              onCollapse={collapse}
            />
          </div>
        </>
      )}
    </dialog>
  )
}
