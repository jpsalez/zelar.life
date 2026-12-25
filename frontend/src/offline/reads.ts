import { isOwned, readAll, readOne, remove, write } from './db.ts'

type Read = { path: string; data: unknown; savedAt: string }

// As leituras que a spec 15 manda ter sem internet. Conversa, avisos, equipe e
// relatórios não ficam no aparelho.
const KEPT = [
  /^\/patients$/,
  /^\/patients\/[^/]+\/(plan|emergency-sheet|vitals-ranges|supplies|handoffs\/to-receive)$/,
  /^\/patients\/[^/]+\/(tasks|records|schedule)\?/,
  /^\/me\/(shifts\/active|agenda\?.*)$/,
]
const KEPT_MS = 8 * 86_400_000 // hoje e os 7 dias anteriores

// A leitura mais antiga mostrada desde que a rede caiu: é dela a hora que a
// faixa de estado diz.
let oldestShown: string | null = null
const listeners = new Set<() => void>()

export const getOldestShown = () => oldestShown

export function subscribeShown(listener: () => void) {
  listeners.add(listener)
  return () => {
    listeners.delete(listener)
  }
}

function setOldestShown(savedAt: string | null) {
  if (savedAt === oldestShown) return
  oldestShown = savedAt
  listeners.forEach((listener) => listener())
}

// Guardar é um extra: uma falha aqui não pode derrubar a leitura que deu certo.
export async function remember(path: string, data: unknown) {
  setOldestShown(null)
  if (!KEPT.some((pattern) => pattern.test(path))) return
  try {
    if (!(await isOwned())) return
    const savedAt = new Date().toISOString()
    await write('reads', path, { path, data, savedAt } satisfies Read)
  } catch {
    // Sem espaço ou sem IndexedDB: segue sem a cópia.
  }
}

export async function recall(path: string) {
  try {
    const read = (await isOwned())
      ? await readOne<Read>('reads', path)
      : undefined
    if (read && (!oldestShown || read.savedAt < oldestShown)) {
      setOldestShown(read.savedAt)
    }
    return read
  } catch {
    return undefined
  }
}

export const forgetPatientReads = (patientId: string) =>
  remove(
    'reads',
    IDBKeyRange.bound(
      `/patients/${patientId}/`,
      `/patients/${patientId}/\uffff`,
    ),
  )

const patientOf = (path: string) => path.match(/^\/patients\/([^/?]+)\//)?.[1]

// De quais pacientes há leituras guardadas.
export async function storedPatientIds() {
  const reads = await readAll<Read>('reads')
  return reads.flatMap(({ path }) => patientOf(path) ?? [])
}

// A agenda e o turno da pessoa também falam do paciente.
export const forgetOwnReads = () =>
  remove('reads', IDBKeyRange.bound('/me/', '/me/\uffff'))

// Por idade, com ou sem sessão: o que ficou de uma sessão derrubada também
// vence.
export async function pruneReads() {
  const reads = await readAll<Read>('reads')
  const limit = new Date(Date.now() - KEPT_MS).toISOString()
  const old = reads.filter(({ savedAt }) => savedAt < limit)
  await Promise.all(old.map(({ path }) => remove('reads', path)))
}

// Depois de um envio aceito, as tarefas e os registros guardados do paciente
// estão velhos, em qualquer dia: melhor não ter do que mostrar a dose por dar.
export const forgetDayReads = (patientIds: string[]) =>
  Promise.all(
    [...new Set(patientIds)].flatMap((id) =>
      ['tasks', 'records'].map((list) =>
        remove(
          'reads',
          IDBKeyRange.bound(
            `/patients/${id}/${list}?`,
            `/patients/${id}/${list}?\uffff`,
          ),
        ),
      ),
    ),
  )
