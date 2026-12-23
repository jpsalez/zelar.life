// Simulado até o back-end existir: as funções já têm a assinatura da API real,
// então só o corpo delas muda na integração.
import { describeMedication, describeRoutine } from '../utils/planText.ts'
import { getCurrentUser } from './auth.ts'
import { assertResponsible } from './care.ts'

export type Days =
  | { kind: 'every_day' }
  | { kind: 'weekdays'; days: number[] } // 0 = domingo
  | { kind: 'every_n_days'; every: number; from: string }

export type Schedule =
  | { kind: 'fixed'; times: string[] } // "08:00"
  | { kind: 'interval'; everyHours: number; startsAt: string }
  | {
      kind: 'as_needed'
      reason: string
      minIntervalHours: number
      maxPerDay: number
    }

export type MedicationForm =
  'tablet' | 'capsule' | 'drops' | 'ml' | 'sachet' | 'patch' | 'ointment'
export type MedicationRoute =
  'oral' | 'topical' | 'inhaled' | 'sublingual' | 'injectable'
export type Condition = 'none' | 'fasting' | 'before_meal' | 'after_meal'

type PlanItemFields = {
  id: string
  status: 'active' | 'suspended'
  suspendedReason?: string
  createdAt: string
}

export type Medication = PlanItemFields & {
  name: string
  strength: string
  form: MedicationForm
  amount: number
  route: MedicationRoute
  schedule: Schedule
  days: Days
  condition: Condition
  duration: { kind: 'continuous' } | { kind: 'period'; until: string }
  lateToleranceMinutes: number
  prescribedBy?: string
  notes?: string
}

export type RoutineType =
  | 'meal'
  | 'bath'
  | 'hygiene'
  | 'vitals'
  | 'exercise'
  | 'hydration'
  | 'repositioning'
  | 'diaper'
  | 'walk'
  | 'other'
export type VitalKind =
  'pressure' | 'glucose' | 'saturation' | 'temperature' | 'weight'
// Faixa crítica de uma medida. Na pressão, `max` é a máxima e `diastolic` a
// mínima (180 por 110).
export type Limits = { min?: number; max?: number; diastolic?: number }

export type Routine = PlanItemFields & {
  type: RoutineType
  name: string
  timing:
    | { kind: 'fixed'; time: string }
    | { kind: 'window'; from: string; to: string }
  recurrence: Days
  instructions?: string
  lateToleranceMinutes: number
  vitals?: {
    measure: VitalKind[]
    critical: Partial<Record<VitalKind, Limits>>
  }
}

export type CareNote = {
  id: string
  kind: 'restriction' | 'protocol'
  title: string
  text: string
}
export type Contact = {
  id: string
  kind: 'family' | 'doctor' | 'emergency' | 'health_plan' | 'pharmacy'
  name: string
  phone: string
  note?: string
}
export type HistoryEntry = {
  id: string
  at: string // ISO
  by: string
  what: string
  before?: string
  after?: string
  reason?: string
}
export type CarePlan = {
  medications: Medication[]
  routines: Routine[]
  notes: CareNote[]
  contacts: Contact[]
}

type Draft<T> = Omit<T, 'id' | 'status' | 'createdAt'> & { id?: string }
export type MedicationInput = Draft<Medication>
export type RoutineInput = Draft<Routine>
export type PlanItemRef = { kind: 'medication' | 'routine'; id: string }

// Valores padrão; temperatura e peso não têm padrão.
export const DEFAULT_LIMITS: Partial<Record<VitalKind, Limits>> = {
  pressure: { max: 180, diastolic: 110 },
  glucose: { min: 54, max: 300 },
  saturation: { min: 90 },
}

const DAY_MS = 24 * 60 * 60 * 1000
const networkDelay = () => new Promise((resolve) => setTimeout(resolve, 300))
const hoursAgo = (hours: number) =>
  new Date(Date.now() - hours * 60 * 60 * 1000).toISOString()
const at = (daysAgo: number, clock: string) => {
  const moment = new Date(Date.now() - daysAgo * DAY_MS)
  const [hours, minutes] = clock.split(':').map(Number)
  moment.setHours(hours, minutes, 0, 0)
  return moment.toISOString()
}

export const isMedication = (item: Medication | Routine): item is Medication =>
  'strength' in item

export const planItemTitle = (item: Medication | Routine) =>
  isMedication(item) ? `${item.name} ${item.strength}`.trim() : item.name

export const canDeletePlanItem = (item: Medication | Routine) =>
  Date.now() - new Date(item.createdAt).getTime() < DAY_MS

export const planItemRef = (item: Medication | Routine): PlanItemRef => ({
  kind: isMedication(item) ? 'medication' : 'routine',
  id: item.id,
})

const everyDay = { kind: 'every_day' } as const
const continuous = { kind: 'continuous' } as const
const medication = (
  id: string,
  fields: Partial<Medication> &
    Pick<Medication, 'name' | 'strength' | 'schedule'>,
): Medication => ({
  form: 'tablet',
  amount: 1,
  route: 'oral',
  days: everyDay,
  condition: 'none',
  duration: continuous,
  lateToleranceMinutes: 60,
  status: 'active',
  createdAt: at(30, '09:00'),
  id,
  ...fields,
})
const routine = (
  id: string,
  fields: Partial<Routine> & Pick<Routine, 'type' | 'name' | 'timing'>,
): Routine => ({
  recurrence: everyDay,
  lateToleranceMinutes: 30,
  status: 'active',
  createdAt: at(30, '09:00'),
  id,
  ...fields,
})
const fixed = (...times: string[]): Schedule => ({ kind: 'fixed', times })
const meal = (id: string, name: string, time: string) =>
  routine(id, { type: 'meal', name, timing: { kind: 'fixed', time } })

const plans: Record<string, CarePlan> = {
  maria: {
    medications: [
      medication('losartan', {
        name: 'Losartana',
        strength: '50 mg',
        schedule: fixed('08:00', '20:00'),
        prescribedBy: 'Dra. Helena',
        createdAt: hoursAgo(3),
      }),
      medication('metformin', {
        name: 'Metformina',
        strength: '850 mg',
        schedule: fixed('08:00', '12:00', '20:00'),
        condition: 'after_meal',
      }),
      medication('dipyrone', {
        name: 'Dipirona',
        strength: '500 mg',
        schedule: {
          kind: 'as_needed',
          reason: 'Dor ou febre',
          minIntervalHours: 6,
          maxPerDay: 4,
        },
      }),
      medication('simvastatin', {
        name: 'Sinvastatina',
        strength: '20 mg',
        schedule: fixed('21:00'),
        status: 'suspended',
        suspendedReason: 'Trocada pelo médico',
      }),
    ],
    routines: [
      meal('breakfast', 'Café da manhã', '07:30'),
      meal('lunch', 'Almoço', '12:00'),
      meal('dinner', 'Jantar', '19:30'),
      routine('vitals', {
        type: 'vitals',
        name: 'Sinais vitais',
        timing: { kind: 'fixed', time: '07:30' },
        vitals: {
          measure: ['pressure', 'glucose'],
          critical: {
            pressure: DEFAULT_LIMITS.pressure,
            glucose: DEFAULT_LIMITS.glucose,
          },
        },
      }),
      routine('bath', {
        type: 'bath',
        name: 'Banho de chuveiro',
        timing: { kind: 'window', from: '09:00', to: '10:00' },
      }),
      routine('repositioning', {
        type: 'repositioning',
        name: 'Mudança de posição',
        timing: { kind: 'fixed', time: '14:00' },
      }),
      routine('walk', {
        type: 'walk',
        name: 'Caminhada',
        timing: { kind: 'fixed', time: '18:00' },
        instructions: 'Com apoio do andador',
      }),
    ],
    notes: [
      {
        id: 'allergy',
        kind: 'restriction',
        title: 'Alergia',
        text: 'Penicilina',
      },
      {
        id: 'diet',
        kind: 'restriction',
        title: 'Dieta',
        text: 'Pouco sal e sem açúcar refinado',
      },
      {
        id: 'mobility',
        kind: 'restriction',
        title: 'Mobilidade',
        text: 'Anda com andador, sempre com apoio',
      },
      {
        id: 'pressure',
        kind: 'protocol',
        title: 'A pressão passar de 180 por 110',
        text: 'Sentar, repetir a medida em 10 minutos e ligar para a Dra. Helena.',
      },
      {
        id: 'fall',
        kind: 'protocol',
        title: 'Ela cair',
        text: 'Não levantar na hora. Ver se tem dor e ligar para a emergência.',
      },
    ],
    contacts: [
      {
        id: 'carla',
        kind: 'family',
        name: 'Carla Souza',
        phone: '(11) 91234-5678',
        note: 'Filha',
      },
      {
        id: 'helena',
        kind: 'doctor',
        name: 'Dra. Helena',
        phone: '(11) 98888-1234',
        note: 'Cardiologista',
      },
      { id: 'samu', kind: 'emergency', name: 'SAMU', phone: '192' },
      {
        id: 'health-plan',
        kind: 'health_plan',
        name: 'Plano de saúde',
        phone: '(11) 4000-1234',
      },
      {
        id: 'pharmacy',
        kind: 'pharmacy',
        name: 'Farmácia Central',
        phone: '(11) 3333-4455',
      },
    ],
  },
  jose: {
    medications: [
      medication('enalapril', {
        name: 'Enalapril',
        strength: '10 mg',
        schedule: fixed('08:00'),
      }),
      medication('omeprazole', {
        name: 'Omeprazol',
        strength: '20 mg',
        form: 'capsule',
        schedule: fixed('07:00'),
        condition: 'fasting',
      }),
    ],
    routines: [
      meal('lunch', 'Almoço', '12:30'),
      routine('snack', {
        type: 'meal',
        name: 'Lanche',
        timing: { kind: 'fixed', time: '16:00' },
      }),
    ],
    notes: [
      {
        id: 'diet',
        kind: 'restriction',
        title: 'Dieta',
        text: 'Sem frituras',
      },
    ],
    contacts: [
      {
        id: 'doctor',
        kind: 'doctor',
        name: 'Dr. Paulo',
        phone: '(11) 97777-2222',
        note: 'Clínico geral',
      },
      { id: 'samu', kind: 'emergency', name: 'SAMU', phone: '192' },
    ],
  },
}

const histories: Record<string, HistoryEntry[]> = {
  maria: [
    {
      id: 'h1',
      at: at(0, '14:02'),
      by: 'Carla Souza',
      what: 'Suspendeu a Sinvastatina 20 mg',
      reason: 'Trocada pelo médico',
    },
    {
      id: 'h2',
      at: at(3, '09:15'),
      by: 'Carla Souza',
      what: 'Mudou os horários da Metformina 850 mg',
      before: '08:00 e 20:00',
      after: '08:00, 12:00 e 20:00',
    },
    {
      id: 'h3',
      at: at(6, '16:40'),
      by: 'Carla Souza',
      what: 'Adicionou a Dipirona 500 mg',
      after: 'Se dor ou febre · mínimo 6 h entre doses',
    },
    {
      id: 'h4',
      at: at(9, '10:20'),
      by: 'Carla Souza',
      what: 'Mudou a faixa de aviso da pressão',
      before: '180 por 110',
      after: '170 por 100',
      reason: 'Pedido da Dra. Helena',
    },
  ],
  jose: [],
}

const planOf = (patientId: string): CarePlan =>
  plans[patientId] ?? { medications: [], routines: [], notes: [], contacts: [] }

function log(patientId: string, entry: Omit<HistoryEntry, 'id' | 'at' | 'by'>) {
  histories[patientId] = [
    {
      id: crypto.randomUUID(),
      at: new Date().toISOString(),
      by: getCurrentUser()?.name ?? 'Você',
      ...entry,
    },
    ...(histories[patientId] ?? []),
  ]
}

const withItem = <T extends { id: string }>(list: T[], item: T) =>
  list.some(({ id }) => id === item.id)
    ? list.map((other) => (other.id === item.id ? item : other))
    : [...list, item]

function later(effectiveFrom: string) {
  const start = new Date(effectiveFrom)
  return start.getTime() > Date.now() + 60_000
    ? `vale a partir de ${start.toLocaleDateString('pt-BR')}`
    : undefined
}

export async function getPlan(patientId: string): Promise<CarePlan> {
  await networkDelay()
  return planOf(patientId)
}

export async function getPlanHistory(
  patientId: string,
): Promise<HistoryEntry[]> {
  await networkDelay()
  return histories[patientId] ?? []
}

export async function saveMedication(
  patientId: string,
  input: MedicationInput,
  effectiveFrom: string,
): Promise<Medication> {
  await networkDelay()
  assertResponsible(patientId)
  const plan = planOf(patientId)
  const previous = plan.medications.find(({ id }) => id === input.id)
  const item: Medication = previous
    ? { ...previous, ...input }
    : {
        ...input,
        id: crypto.randomUUID(),
        status: 'active',
        createdAt: new Date().toISOString(),
      }
  plans[patientId] = {
    ...plan,
    medications: withItem(plan.medications, item),
  }
  log(patientId, {
    what: `${previous ? 'Mudou' : 'Adicionou'} ${planItemTitle(item)}`,
    before: previous && describeMedication(previous),
    after: describeMedication(item),
    reason: later(effectiveFrom),
  })
  return item
}

export async function saveRoutine(
  patientId: string,
  input: RoutineInput,
  effectiveFrom: string,
): Promise<Routine> {
  await networkDelay()
  assertResponsible(patientId)
  const plan = planOf(patientId)
  const previous = plan.routines.find(({ id }) => id === input.id)
  const item: Routine = previous
    ? { ...previous, ...input }
    : {
        ...input,
        id: crypto.randomUUID(),
        status: 'active',
        createdAt: new Date().toISOString(),
      }
  plans[patientId] = { ...plan, routines: withItem(plan.routines, item) }
  log(patientId, {
    what: `${previous ? 'Mudou' : 'Adicionou'} ${planItemTitle(item)}`,
    before: previous && describeRoutine(previous),
    after: describeRoutine(item),
    reason: later(effectiveFrom),
  })
  return item
}

function findItem(patientId: string, { kind, id }: PlanItemRef) {
  const plan = planOf(patientId)
  const list: (Medication | Routine)[] =
    kind === 'medication' ? plan.medications : plan.routines
  const item = list.find((other) => other.id === id)
  if (!item) throw new Error('Item não encontrado.')
  return item
}

// Muda campos comuns de uma medicação ou rotina (ou a tira do plano, sem campos).
function patchItem(
  patientId: string,
  { kind, id }: PlanItemRef,
  fields?: Partial<PlanItemFields>,
) {
  const plan = planOf(patientId)
  const apply = <T extends PlanItemFields>(list: T[]) =>
    fields
      ? list.map((item) => (item.id === id ? { ...item, ...fields } : item))
      : list.filter((item) => item.id !== id)
  plans[patientId] =
    kind === 'medication'
      ? { ...plan, medications: apply(plan.medications) }
      : { ...plan, routines: apply(plan.routines) }
}

export async function suspendPlanItem(
  patientId: string,
  ref: PlanItemRef,
  reason: string,
  effectiveFrom: string,
): Promise<void> {
  await networkDelay()
  assertResponsible(patientId)
  const item = findItem(patientId, ref)
  patchItem(patientId, ref, { status: 'suspended', suspendedReason: reason })
  log(patientId, {
    what: `Suspendeu ${planItemTitle(item)}`,
    reason: [reason, later(effectiveFrom)].filter(Boolean).join(' · '),
  })
}

export async function reactivatePlanItem(
  patientId: string,
  ref: PlanItemRef,
): Promise<void> {
  await networkDelay()
  assertResponsible(patientId)
  const item = findItem(patientId, ref)
  patchItem(patientId, ref, { status: 'active', suspendedReason: undefined })
  log(patientId, { what: `Reativou ${planItemTitle(item)}` })
}

// Só nas primeiras 24 h: depois disso o certo é suspender.
export async function deletePlanItem(
  patientId: string,
  ref: PlanItemRef,
): Promise<void> {
  await networkDelay()
  assertResponsible(patientId)
  const item = findItem(patientId, ref)
  if (!canDeletePlanItem(item)) {
    throw new Error('Depois de 24 horas só é possível suspender.')
  }
  patchItem(patientId, ref)
  log(patientId, { what: `Excluiu ${planItemTitle(item)}` })
}

export async function saveContact(
  patientId: string,
  contact: Omit<Contact, 'id'> & { id?: string },
) {
  await networkDelay()
  assertResponsible(patientId)
  const plan = planOf(patientId)
  const item = { ...contact, id: contact.id ?? crypto.randomUUID() }
  plans[patientId] = { ...plan, contacts: withItem(plan.contacts, item) }
}

export async function deleteContact(patientId: string, contactId: string) {
  await networkDelay()
  assertResponsible(patientId)
  const plan = planOf(patientId)
  plans[patientId] = {
    ...plan,
    contacts: plan.contacts.filter(({ id }) => id !== contactId),
  }
}

// Simulado: devolve duas receitas fixas; um arquivo que não é imagem não é lido.
export async function readPrescription(
  photo: File,
): Promise<MedicationInput[]> {
  await new Promise((resolve) => setTimeout(resolve, 2000))
  if (!photo.type.startsWith('image/')) return []
  return [
    {
      name: 'Losartana',
      strength: '50 mg',
      form: 'tablet',
      amount: 1,
      route: 'oral',
      schedule: fixed('08:00', '20:00'),
      days: everyDay,
      condition: 'after_meal',
      duration: continuous,
      lateToleranceMinutes: 60,
      prescribedBy: 'Dra. Helena',
    },
    {
      name: 'Omeprazol',
      strength: '20 mg',
      form: 'capsule',
      amount: 1,
      route: 'oral',
      schedule: fixed('07:00'),
      days: everyDay,
      condition: 'fasting',
      duration: continuous,
      lateToleranceMinutes: 60,
      prescribedBy: 'Dra. Helena',
    },
  ]
}
