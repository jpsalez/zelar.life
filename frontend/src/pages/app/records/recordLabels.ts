import type { RoutineType } from '../../../api/plan.ts'
import type {
  BathData,
  IncidentData,
  MealData,
  RecordData,
  RecordType,
  TaskStatus,
} from '../../../api/records.ts'

// Os tipos que se registram na tela. "Estado geral" entra pelo Assistente.
export type FormType = Exclude<RecordType, 'mood'>

export const FORM_TYPES: FormType[] = [
  'medication',
  'meal',
  'bath',
  'vitals',
  'exercise',
  'sleep',
  'incident',
  'hygiene',
  'hydration',
  'repositioning',
  'diaper',
  'walk',
  'other',
]

export const TYPE_LABELS: Record<FormType, string> = {
  medication: 'Medicação',
  meal: 'Refeição',
  bath: 'Banho e higiene',
  vitals: 'Sinais vitais',
  exercise: 'Exercício',
  sleep: 'Sono',
  incident: 'Ocorrência',
  hygiene: 'Higiene',
  hydration: 'Água',
  repositioning: 'Mudança de posição',
  diaper: 'Fralda',
  walk: 'Caminhada',
  other: 'Outro',
}

// O nome do registro quando ele não pertence a uma tarefa.
export function recordTitle(data: RecordData) {
  if (data.type === 'mood') return 'Estado geral'
  const name = data.type === 'medication' && data.name?.trim()
  return name || TYPE_LABELS[data.type]
}

export const STATUS_LABELS: Record<TaskStatus, string> = {
  pending: 'Pendente',
  late: 'Atrasada',
  done: 'Feita',
  doneLate: 'Feita com atraso',
  skipped: 'Não feita',
}

export const toFormType = (type: RecordType) =>
  FORM_TYPES.find((formType) => formType === type)

// O que dá para deixar "para fazer": remédio é do Plano; sono e ocorrência só
// se contam depois.
export const toRoutineType = (type: FormType): RoutineType | undefined =>
  type === 'medication' || type === 'sleep' || type === 'incident'
    ? undefined
    : type

export const MEAL_AMOUNTS: Record<MealData['accepted'], string> = {
  all: 'Tudo',
  threeQuarters: '3/4',
  half: 'Metade',
  quarter: '1/4',
}

export const BATH_KINDS: Record<BathData['kind'], string> = {
  shower: 'Chuveiro',
  bed: 'Leito',
  seat: 'Assento',
}

export const INCIDENT_CATEGORIES: Record<IncidentData['category'], string> = {
  fall: 'Queda',
  unwell: 'Mal-estar',
  other: 'Outro',
}

export const SEVERITIES: Record<IncidentData['severity'], string> = {
  mild: 'Leve',
  moderate: 'Moderada',
  severe: 'Grave',
}

const REASONS_BY_TYPE: Partial<Record<FormType, string[]>> = {
  meal: ['Recusou comer', 'Sem apetite', 'Dormindo', 'Passando mal'],
  medication: ['Recusou o remédio', 'Vomitou', 'Acabou o remédio', 'Dormindo'],
  bath: ['Recusou', 'Muito cansada', 'Passando mal'],
  exercise: ['Recusou', 'Muito cansada', 'Passando mal'],
  vitals: ['Sem o aparelho', 'Recusou', 'Dormindo'],
}

// Frases prontas do "Não fiz"; só preenchem o texto, que continua livre.
export const skipReasons = (type: FormType) =>
  REASONS_BY_TYPE[type] ?? ['Recusou', 'Dormindo', 'Passando mal']
