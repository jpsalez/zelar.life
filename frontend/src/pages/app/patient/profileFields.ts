import type { PatientProfile } from '../../../api/patient.ts'
import type { EditField } from './EditForm.tsx'

export type Block = 'identity' | 'health' | 'care'

type Values = Record<string, string>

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
    toProfile: (values: Values) => Partial<PatientProfile>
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
      { name: 'meals', label: 'Refeições', value: profile.routine.meals },
      {
        name: 'bedtime',
        label: 'Dorme às',
        type: 'time',
        value: profile.routine.bedtime,
      },
      {
        name: 'coverage',
        label: 'Precisa de companhia',
        value: profile.coverage,
        options: [
          '',
          'Sem cuidador fixo',
          'Horário comercial',
          '12 h',
          '24 h',
        ].map((value) => ({ value, label: value || 'Não informado' })),
      },
    ],
    toProfile: ({ personality, coverage, wakeUp, meals, bedtime }) => ({
      personality,
      coverage,
      routine: { wakeUp, meals, bedtime },
    }),
  },
}
