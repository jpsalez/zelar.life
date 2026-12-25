import { api } from '../api/http.ts'
import { getExtraRecords, getTasks, getVitalsRanges } from '../api/records.ts'
import { addDays } from '../utils/date.ts'
import { remember } from './reads.ts'

type Changes = {
  accessRemoved: boolean
  plan?: unknown
  emergencySheet?: unknown
  supplies: unknown[]
}

// O que a spec 15 manda ter no aparelho, por paciente. O plano, a ficha de
// emergência e a Reposição vêm de `/sync/changes`, que não conta como consulta
// à ficha na auditoria; o cursor de agora dispensa os registros, que a tela não
// lê daqui.
export async function downloadPatient(patientId: string, today: string) {
  const base = `/patients/${patientId}`
  const changes = await api<Changes>(
    `/sync/changes?patientId=${patientId}&cursor=${new Date().toISOString()}`,
  )
  if (changes.accessRemoved) return
  await Promise.allSettled([
    changes.plan && remember(`${base}/plan`, changes.plan),
    changes.emergencySheet &&
      remember(`${base}/emergency-sheet`, changes.emergencySheet),
    remember(`${base}/supplies`, changes.supplies),
    // Amanhã também: o plantão da noite vira o dia sem rede.
    ...[today, addDays(today, 1)].flatMap((date) => [
      getTasks(patientId, date),
      getExtraRecords(patientId, date),
    ]),
    getVitalsRanges(patientId),
  ])
}
