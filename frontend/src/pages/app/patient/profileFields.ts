import type { PatientProfile, ProfileChanges } from '../../../api/patient.ts'
import { joinList } from '../../../utils/planText.ts'
import { WEEKDAYS } from '../schedule/dates.ts'
import type { EditField } from './EditForm.tsx'

export type Block = 'identity' | 'health' | 'care'

type Values = Record<string, string>

const EVERY_DAY = [0, 1, 2, 3, 4, 5, 6]

// Sem nenhuma janela, a cobertura é o dia todo.
const COVERAGE = [
  { value: 'always', label: 'O dia todo', windows: [] },
  {
    value: 'half',
    label: '12 h (07h às 19h)',
    windows: [{ days: EVERY_DAY, from: '07:00', to: '19:00' }],
  },
  {
    value: 'office',
    label: 'Horário comercial (seg. a sex., 08h às 18h)',
    windows: [{ days: [1, 2, 3, 4, 5], from: '08:00', to: '18:00' }],
  },
]

// Sem cuidador fixo: a Escala não mostra horário vago.
const NO_COVERAGE = { value: 'none', label: 'Sem cuidador fixo' }

type Coverage = Pick<PatientProfile, 'coverage' | 'noCoverage'>

const coverageChoice = ({ coverage, noCoverage }: Coverage) =>
  noCoverage
    ? NO_COVERAGE
    : COVERAGE.find(
        ({ windows }) => JSON.stringify(windows) === JSON.stringify(coverage),
      )

const describeDays = (days: number[]) =>
  days.length === EVERY_DAY.length
    ? 'todo dia'
    : joinList(days.map((day) => WEEKDAYS[day]))

export const describeCoverage = (profile: Coverage) =>
  coverageChoice(profile)?.label ??
  profile.coverage
    .map(({ days, from, to }) => `${describeDays(days)}, ${from} às ${to}`)
    .join('; ')

const toList = (text: string) =>
  text
    .split(',')
    .map((item) => item.trim())
    .filter(Boolean)

export const identityFields = (profile?: PatientProfile): EditField[] => [
  {
    name: 'fullName',
    label: 'Nome completo',
    value: profile?.fullName ?? '',
    required: 'Escreva o nome.',
  },
  {
    name: 'nickname',
    label: 'Como gosta de ser chamado',
    value: profile?.nickname ?? '',
    placeholder: 'Ex.: Dona Maria',
    required: 'Escreva como essa pessoa gosta de ser chamada.',
  },
  {
    name: 'birthDate',
    label: 'Data de nascimento',
    type: 'date',
    value: profile?.birthDate ?? '',
    required: 'Informe a data de nascimento.',
  },
  {
    name: 'street',
    label: 'Endereço (rua e número)',
    value: profile?.address.street ?? '',
    required:
      'O endereço é obrigatório: ele é informado ao 192 numa emergência.',
  },
  {
    name: 'complement',
    label: 'Complemento',
    value: profile?.address.complement ?? '',
  },
  {
    name: 'city',
    label: 'Cidade',
    value: profile?.address.city ?? '',
    required: 'Informe a cidade.',
  },
]

// No cadastro só há a escolha de não ter cuidador fixo; as faixas ficam para
// a Ficha.
export const newPatientFields = (): EditField[] => [
  ...identityFields(),
  {
    name: 'coverage',
    label: 'Precisa de companhia',
    value: COVERAGE[0].value,
    options: [COVERAGE[0], NO_COVERAGE],
  },
]

export const newPatientFrom = (values: Values) => ({
  ...identityFrom(values),
  noCoverage: values.coverage === NO_COVERAGE.value,
})

export const identityFrom = ({
  street,
  complement,
  city,
  fullName,
  nickname,
  birthDate,
}: Values) => ({
  fullName,
  nickname,
  birthDate,
  address: { street, complement, city },
})

export const BLOCKS: Record<
  Block,
  {
    title: string
    fields: (profile: PatientProfile) => EditField[]
    toProfile: (values: Values, profile: PatientProfile) => ProfileChanges
  }
> = {
  identity: {
    title: 'Dados pessoais',
    fields: identityFields,
    toProfile: identityFrom,
  },
  health: {
    title: 'Saúde',
    fields: (profile) => [
      {
        name: 'allergies',
        label: 'Alergias (separe por vírgula)',
        value: profile.allergies.join(', '),
      },
      {
        name: 'conditions',
        label: 'Condições (separe por vírgula)',
        value: profile.conditions.join(', '),
      },
      { name: 'mobility', label: 'Como se locomove', value: profile.mobility },
      {
        name: 'planName',
        label: 'Plano de saúde',
        value: profile.healthPlan?.name ?? '',
      },
      {
        name: 'planNumber',
        label: 'Número da carteirinha',
        value: profile.healthPlan?.number ?? '',
      },
    ],
    toProfile: (values) => ({
      allergies: toList(values.allergies),
      conditions: toList(values.conditions),
      mobility: values.mobility,
      healthPlan: values.planName
        ? { name: values.planName, number: values.planNumber }
        : null,
    }),
  },
  care: {
    title: 'Jeito e rotina',
    fields: (profile) => [
      {
        name: 'personality',
        label: 'Gostos e o que acalma',
        value: profile.personality,
      },
      {
        name: 'wakeUp',
        label: 'Acorda às',
        type: 'time',
        value: profile.routine.wakeUp,
      },
      {
        name: 'bedtime',
        label: 'Dorme às',
        type: 'time',
        value: profile.routine.bedtime,
      },
      {
        name: 'coverage',
        label: 'Precisa de companhia',
        value: coverageChoice(profile)?.value ?? 'custom',
        options: [
          ...COVERAGE,
          NO_COVERAGE,
          ...(coverageChoice(profile)
            ? []
            : [{ value: 'custom', label: describeCoverage(profile) }]),
        ],
      },
    ],
    toProfile: ({ personality, coverage, wakeUp, bedtime }, profile) => ({
      personality,
      noCoverage: coverage === NO_COVERAGE.value,
      // Ligado com faixas o servidor recusa: vão vazias junto.
      coverage:
        coverage === NO_COVERAGE.value
          ? []
          : (COVERAGE.find(({ value }) => value === coverage)?.windows ??
            profile.coverage),
      routine: { wakeUp, bedtime },
    }),
  },
}
