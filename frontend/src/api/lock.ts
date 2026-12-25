const LOCK_TTL_MS = 10_000
const LOCK_CHECK_MS = 100

const wait = (ms: number) => new Promise((done) => setTimeout(done, ms))

const isHeld = (key: string) =>
  Date.now() - Number(localStorage.getItem(key)?.split(':')[1] ?? 0) <
  LOCK_TTL_MS

// Sem `navigator.locks` (HTTP pelo IP da rede): a vez é marcada no navegador e
// conferida logo depois, para o caso de duas abas marcarem juntas.
async function withStoredLock<T>(key: string, run: () => Promise<T>) {
  const owner = String(Math.random())
  do {
    while (isHeld(key)) await wait(LOCK_CHECK_MS)
    localStorage.setItem(key, `${owner}:${Date.now()}`)
    await wait(LOCK_CHECK_MS)
  } while (!localStorage.getItem(key)?.startsWith(owner))
  const release = () => localStorage.removeItem(key)
  // Fechar ou recarregar no meio não pode deixar a vez presa.
  window.addEventListener('pagehide', release)
  try {
    return await run()
  } finally {
    window.removeEventListener('pagehide', release)
    release()
  }
}

// Uma aba por vez.
export const inTurn = <T>(name: string, run: () => Promise<T>): Promise<T> =>
  navigator.locks
    ? navigator.locks.request(name, run)
    : withStoredLock(`${name}-lock`, run)
