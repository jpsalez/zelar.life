import { Clock, RefreshCw, TriangleAlert, WifiOff } from 'lucide-react'
import { useState, useSyncExternalStore } from 'react'
import { Link } from 'react-router'
import { setNotice } from '../../../offline/outbox.ts'
import { getOldestShown, subscribeShown } from '../../../offline/reads.ts'
import {
  applyUpdate,
  hasUpdate,
  subscribeUpdate,
} from '../../../offline/update.ts'
import { useOnline, useOutbox } from '../../../offline/useOffline.ts'
import { formatMoment } from '../../../utils/date.ts'
import styles from './Sync.module.css'

const plural = (count: number, one: string, many: string) =>
  count === 1 ? `1 ${one}` : `${count} ${many}`

// Faixa de estado (spec 15): sem internet, o que espera envio, o que o servidor
// não aceitou e a versão nova. Some quando não há o que dizer.
export default function SyncStrip() {
  const online = useOnline()
  const { items, sending, notice } = useOutbox()
  const update = useSyncExternalStore(subscribeUpdate, hasUpdate)
  const [later, setLater] = useState(false)
  const waiting = items.filter(({ status }) => status === 'queued').length
  const refused = items.filter(({ status }) => status === 'rejected').length
  const savedAt = useSyncExternalStore(subscribeShown, getOldestShown)
  const offerUpdate = update && !later

  if (online && !waiting && !refused && !notice && !offerUpdate) return null

  return (
    <div className={styles.strip} role="status">
      {!online && (
        <p>
          <WifiOff size={18} aria-hidden />
          Sem internet.{savedAt && ` Dados de ${formatMoment(savedAt)}.`}
          <span className={styles.detail}>
            {' '}
            O plano pode estar desatualizado.
          </span>
        </p>
      )}
      {waiting > 0 && (
        <p>
          <Clock size={18} aria-hidden />
          {sending ? 'Enviando…' : `${waiting} aguardando envio`}
          <Link to="/envios" className="link">
            Ver
          </Link>
        </p>
      )}
      {refused > 0 && (
        <p>
          <TriangleAlert size={18} aria-hidden className={styles.warning} />
          {plural(refused, 'envio não foi aceito', 'envios não foram aceitos')}
          <Link to="/envios" className="link">
            Ver
          </Link>
        </p>
      )}
      {notice && (
        <p>
          {notice}
          <button type="button" onClick={() => setNotice('')}>
            Fechar
          </button>
        </p>
      )}
      {offerUpdate && (
        <p>
          <RefreshCw size={18} aria-hidden />
          Há uma versão nova.
          <button type="button" onClick={applyUpdate}>
            Atualizar
          </button>
          <button type="button" onClick={() => setLater(true)}>
            Depois
          </button>
        </p>
      )}
    </div>
  )
}
