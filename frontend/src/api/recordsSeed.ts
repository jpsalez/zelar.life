// Dados de exemplo das Tarefas. Este arquivo some na integração com o back-end.
// Importa só tipos de `records.ts`, para não criar ciclo de valores entre os dois.
import { firstName, getCurrentUser } from './auth.ts'
import type { Task, CareRecord, RecordData, VitalsRange } from './records.ts'
import { addMinutes } from '../utils/date.ts'

export type Template = {
  key: string
  kind: Task['kind']
  recordType: Task['recordType']
  title: string
  time: string // "HH:mm", ou início da janela
  windowMinutes?: number // banho 09:00–10:00
  data: RecordData
  asNeeded?: {
    takenBefore: number
    lastAt: string // "HH:mm" da última dose antes de o app abrir
    maxPerDay: number
    minIntervalHours: number
  }
}

const given = (dose: string): RecordData => ({
  type: 'medication',
  dose,
})
const meal = (food: string, accepted: 'all' | 'threeQuarters'): RecordData => ({
  type: 'meal',
  food,
  accepted,
  fluidsMl: accepted === 'all' ? 0 : 200,
})
const bath: RecordData = { type: 'bath', kind: 'shower' }
const exercise: RecordData = { type: 'exercise' }

type Fields = Pick<Template, 'time' | 'title' | 'data'> & Partial<Template>

const routine = (
  key: string,
  recordType: Template['recordType'],
  fields: Fields,
): Template => ({
  key,
  kind: 'routine',
  recordType,
  ...fields,
})
const medication = (key: string, fields: Fields): Template => ({
  key,
  kind: 'medication',
  recordType: 'medication',
  ...fields,
})

// A situação de cada item sai do relógio real (ver `getTasks`).
export const TEMPLATES: Record<string, Template[]> = {
  maria: [
    medication('losartan-morning', {
      time: '07:00',
      title: 'Losartana 50 mg',
      data: given('50 mg'),
    }),
    routine('breakfast', 'meal', {
      time: '07:30',
      title: 'Café da manhã',
      data: meal('Pão com café', 'threeQuarters'),
    }),
    routine('bath', 'bath', {
      time: '09:00',
      windowMinutes: 60,
      title: 'Banho',
      data: bath,
    }),
    routine('pressure', 'vitals', {
      time: '10:00',
      title: 'Sinais vitais',
      data: { type: 'vitals', systolic: 120, diastolic: 80 },
    }),
    routine('lunch', 'meal', {
      time: '12:00',
      title: 'Almoço',
      data: meal('Arroz, feijão e frango', 'all'),
    }),
    medication('metformin', {
      time: '12:00',
      title: 'Metformina 850 mg',
      data: given('850 mg'),
    }),
    routine('reposition', 'exercise', {
      time: '14:00',
      title: 'Mudança de posição',
      data: exercise,
    }),
    routine('snack', 'meal', {
      time: '16:00',
      title: 'Lanche',
      data: meal('Fruta e iogurte', 'all'),
    }),
    routine('walk', 'exercise', {
      time: '18:00',
      title: 'Caminhada',
      data: exercise,
    }),
    routine('dinner', 'meal', {
      time: '19:30',
      title: 'Jantar',
      data: meal('Sopa', 'threeQuarters'),
    }),
    medication('losartan-night', {
      time: '20:00',
      title: 'Losartana 50 mg',
      data: given('50 mg'),
    }),
    medication('simvastatin', {
      time: '21:00',
      title: 'Sinvastatina 20 mg',
      data: given('20 mg'),
    }),
    {
      key: 'dipyrone',
      kind: 'asNeeded',
      recordType: 'medication',
      title: 'Dipirona 500 mg',
      time: '14:30',
      data: given('500 mg'),
      asNeeded: {
        takenBefore: 1,
        lastAt: '08:30',
        maxPerDay: 4,
        minIntervalHours: 6,
      },
    },
  ],
  jose: [
    medication('simvastatin', {
      time: '08:00',
      title: 'Sinvastatina 20 mg',
      data: given('20 mg'),
    }),
    routine('breakfast', 'meal', {
      time: '08:00',
      title: 'Café da manhã',
      data: meal('Pão com leite', 'all'),
    }),
    routine('bath', 'bath', {
      time: '09:00',
      windowMinutes: 60,
      title: 'Banho',
      data: bath,
    }),
    routine('lunch', 'meal', {
      time: '12:30',
      title: 'Almoço',
      data: meal('Peixe com legumes', 'all'),
    }),
    routine('walk', 'exercise', {
      time: '16:00',
      title: 'Caminhada',
      data: exercise,
    }),
    routine('dinner', 'meal', {
      time: '19:00',
      title: 'Jantar',
      data: meal('Sopa', 'all'),
    }),
  ],
}

export const VITALS_RANGES: Record<string, VitalsRange> = {
  systolic: { normal: [90, 139], critical: [70, 179] },
  diastolic: { normal: [60, 89], critical: [40, 109] },
  glucose: { normal: [70, 140], critical: [54, 300] },
  temperature: { normal: [36, 37.5], critical: [35, 39.5] },
  saturation: { normal: [94, 100], critical: [90, 100] },
}

// Registro de exemplo de um item que já passou. No Seu José, a Carla (a
// cuidadora) é autora de metade deles, para poder testar a edição.
export function seedRecord(
  patientId: string,
  taskId: string,
  template: Template,
  index: number,
  day: Date,
): CareRecord {
  const user = getCurrentUser()
  const byUser = patientId === 'jose' && user !== null && index % 2 === 0
  return {
    id: `seed:${taskId}`,
    patientId,
    taskId,
    at: addMinutes(day, template.time, 5).toISOString(),
    recordedLate: false,
    by: { name: byUser ? firstName(user) : 'Joana', via: 'form' },
    data: template.data,
    edits: [],
  }
}
