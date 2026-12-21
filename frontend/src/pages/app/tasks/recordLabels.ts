import type {
  BathData,
  IncidentData,
  MealData,
  MedicationData,
  RecordType,
} from '../../../api/records.ts'

// Os tipos que têm formulário. "Estado geral" e "Observação de visita" entram
// pelo Assistente.
export type FormType = Exclude<RecordType, 'mood' | 'visit'>

export const FORM_TYPES: FormType[] = [
  'medication',
  'meal',
  'bath',
  'vitals',
  'exercise',
  'sleep',
  'incident',
]

export const TYPE_LABELS: Record<FormType, string> = {
  medication: 'Medicação',
  meal: 'Refeição',
  bath: 'Banho e higiene',
  vitals: 'Sinais vitais',
  exercise: 'Exercício',
  sleep: 'Sono',
  incident: 'Ocorrência',
}

export const toFormType = (type: RecordType) =>
  FORM_TYPES.find((formType) => formType === type)

export const MEDICATION_OUTCOMES: Record<MedicationData['outcome'], string> = {
  given: 'Dada',
  notGiven: 'Não dada',
  refused: 'Recusou',
}

export const MEDICATION_REASONS: Record<
  NonNullable<MedicationData['reason']>,
  string
> = {
  vomited: 'Vomitou',
  asleep: 'Dormindo',
  ranOut: 'Acabou',
  other: 'Outro',
}

export const MEAL_AMOUNTS: Record<MealData['accepted'], string> = {
  all: 'Tudo',
  threeQuarters: '3/4',
  half: 'Metade',
  quarter: '1/4',
  refused: 'Recusou',
}

export const BATH_KINDS: Record<BathData['kind'], string> = {
  shower: 'Chuveiro',
  bed: 'Leito',
  seat: 'Assento',
}

export const SEVERITIES: Record<IncidentData['severity'], string> = {
  mild: 'Leve',
  moderate: 'Moderada',
  severe: 'Grave',
}

// De um mapa de rótulos para as opções de um ChoiceGroup.
export function toOptions<T extends string>(labels: Record<T, string>) {
  return (Object.keys(labels) as T[]).map((value) => ({
    value,
    label: labels[value],
  }))
}
