import {
  getExtraRecords,
  getTasks,
  getVitalsRanges,
} from '../../../api/records.ts'
import { addDays, todayISO } from '../../../utils/date.ts'
import { alarmText } from './vitals.ts'

// Quanto pode durar a resposta que gravou o registro.
const TURN_MS = 90_000

// A resposta do assistente não traz os valores que ele gravou: busca os sinais
// anotados nela. Ontem também: o das 23:50 pode ser contado depois da meia-noite.
// `repliedAt` é a hora do servidor, como a do registro.
export async function assistantAlarm(patientId: string, repliedAt: string) {
  const days = [todayISO(), addDays(todayISO(), -1)]
  const [ranges, tasks, extras] = await Promise.all([
    getVitalsRanges(patientId),
    Promise.all(days.map((day) => getTasks(patientId, day))),
    Promise.all(days.map((day) => getExtraRecords(patientId, day))),
  ])
  return [
    ...tasks
      .flat()
      .flatMap(({ record, otherRecords = [] }) => [
        ...(record ? [record] : []),
        ...otherRecords,
      ]),
    ...extras.flat().map(({ record }) => record),
  ]
    .filter(
      ({ by, createdAt }) =>
        by.via === 'assistant' &&
        Date.parse(repliedAt) - Date.parse(createdAt) < TURN_MS,
    )
    .map((record) => alarmText(record, ranges))
    .find(Boolean)
}
