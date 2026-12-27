import { finishSignOut, onUserChange } from '../api/session.ts'
import { finishWipe } from './db.ts'
import { onReconnect } from './network.ts'
import { loadOutbox } from './outbox.ts'
import { syncPush } from './push.ts'
import { pruneReads } from './reads.ts'
import { flush } from './sender.ts'
import { registerServiceWorker } from './update.ts'

// A fila sai ao abrir o app, ao voltar a ele, ao reconectar e, depois de uma
// falha, por tentativa com espera crescente (`sender.ts`).
export function startOffline() {
  const restart = () =>
    void finishWipe()
      .then(() => Promise.all([pruneReads(), loadOutbox()]))
      .then(flush, () => {})
  restart()
  onUserChange(restart)
  const notify = () => void syncPush().catch(() => {})
  notify()
  onUserChange(notify)
  void finishSignOut()
  onReconnect(() => {
    void finishSignOut()
    void flush()
    notify()
  })
  document.addEventListener('visibilitychange', () => {
    if (!document.hidden) void flush()
  })
  registerServiceWorker()
}
