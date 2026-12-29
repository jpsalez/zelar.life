// Semeia dados de exemplo no ambiente de desenvolvimento, só pela API pública.
// Uso: node backend/tests/semear-dev.mjs   (outra API local: ZELAR_API=http://localhost:5081)
// Num servidor de teste, só com senha própria: ZELAR_API=https://... ZELAR_SEED_PASSWORD=...
import { randomUUID } from 'node:crypto'

const API = (process.env.ZELAR_API ?? 'http://127.0.0.1:5080').replace(/\/$/, '')
const DEV_PASSWORD = 'zelar-dev-123'
const PASSWORD = process.env.ZELAR_SEED_PASSWORD || DEV_PASSWORD
const CARLA_EMAIL = 'carla@exemplo.com'
const MINUTE = 60_000
const HOUR = 60 * MINUTE
const DAY = 24 * HOUR
const EVERY_DAY = { kind: 'every_day' }

// O paciente vive no fuso de São Paulo, que não tem horário de verão.
const instant = (date, time) => Date.parse(`${date}T${time}:00-03:00`)
const localDate = (at) => new Date(at - 3 * HOUR).toISOString().slice(0, 10)
const addDays = (date, days) => localDate(instant(date, '12:00') + days * DAY)
const iso = (at) => new Date(at).toISOString()

const now = Date.now()
const today = localDate(now)
// O turno em andamento começou na última virada (07:00 ou 19:00); o anterior terminou nela.
const currentStart = [instant(today, '19:00'), instant(today, '07:00'), instant(addDays(today, -1), '19:00')]
  .find((start) => start <= now)
// Um cuidador só lança o que aconteceu há menos de 24 horas.
const previousStart = Math.max(currentStart - 12 * HOUR, now - 23 * HOUR)

const skipped = []

async function call(account, method, path, body) {
  const response = await fetch(`${API}/api/v1${path}`, {
    method,
    headers: { 'Content-Type': 'application/json', ...(account && { Authorization: `Bearer ${account.token}` }) },
    body: body && JSON.stringify(body),
  })
  const text = await response.text()
  if (!response.ok) throw new Error(`${method} ${path}: ${response.status} ${text.slice(0, 200)}`)
  return text ? JSON.parse(text) : null
}

// O que a API recusar fica na lista do que foi pulado, sem parar o resto.
async function attempt(label, run) {
  try {
    return await run()
  } catch (error) {
    skipped.push(`${label} (${error.message})`)
  }
}

// A senha padrão está no código: fora da máquina local, ela abriria as contas para qualquer um.
function requireLocalOrOwnPassword() {
  const { protocol, hostname } = new URL(API)
  if (['127.0.0.1', 'localhost', '[::1]'].includes(hostname)) return
  if (protocol === 'https:' && PASSWORD !== DEV_PASSWORD) return
  console.error(`Recusado: ${API} não é local. Fora daqui, só com https e ZELAR_SEED_PASSWORD.`)
  process.exit(1)
}

async function alreadySeeded() {
  const response = await fetch(`${API}/api/v1/auth/sign-in`, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ email: CARLA_EMAIL, password: PASSWORD }),
  })
  if (response.status === 429) throw new Error('Muitas tentativas de entrada. Espere um minuto e rode de novo.')
  return response.ok
}

async function signUp(name, email, phone) {
  const session = await call(null, 'POST', '/auth/sign-up', {
    name, email, phone, password: PASSWORD, acceptedTerms: true,
  })
  return { name, email, id: session.user.id, token: session.accessToken }
}

const newPatient = (owner, fullName, nickname, birthDate, street) => call(owner, 'POST', '/patients', {
  fullName,
  nickname,
  birthDate,
  address: { street, complement: 'Casa', city: 'São Paulo' },
  consent: {
    givenAs: 'family', givenByName: owner.name, healthData: true, aiProcessing: true, photos: true,
    declaredLegitimacy: true,
  },
})

const invite = (owner, patientId, name, relation, contact, roles) =>
  call(owner, 'POST', `/patients/${patientId}/invitations`, { name, relation, contact, roles })

async function join(owner, patientId, member, relation, roles) {
  const invitation = await invite(owner, patientId, member.name, relation, member.email, roles)
  await call(member, 'POST', `/invitations/${invitation.code}/accept`)
}

async function createPeople() {
  const carla = await signUp('Carla Menezes', CARLA_EMAIL, '11900000001')
  const rafael = await signUp('Rafael Menezes', 'rafael@exemplo.com', '11900000002')
  const joana = await signUp('Joana Ribeiro', 'joana@exemplo.com', '11900000003')
  const sueli = await signUp('Sueli Prado', 'sueli@exemplo.com', '11900000004')
  const maria = await newPatient(carla, 'Maria Aparecida Menezes', 'Dona Maria', '1941-08-17', 'Rua das Acácias, 120')
  // Antes de entrar na equipe da mãe: quem é só familiar não cadastra paciente.
  const jose = await newPatient(rafael, 'José Antônio Menezes', 'Seu José', '1938-03-02', 'Rua dos Ipês, 45')
  await join(carla, maria.id, rafael, 'Filho', ['family'])
  await join(carla, maria.id, joana, 'Cuidadora', ['caregiver'])
  await join(carla, maria.id, sueli, 'Cuidadora', ['caregiver'])
  await invite(carla, maria.id, 'Marta Lopes', 'Folguista', 'marta@exemplo.com', ['caregiver'])
  await join(rafael, jose.id, carla, 'Filha', ['family'])
  return { carla, rafael, joana, sueli, maria, jose }
}

async function fillProfile(carla, P) {
  const { version } = await call(carla, 'GET', `${P}/profile`)
  await call(carla, 'PATCH', `${P}/profile`, {
    version,
    healthPlan: { name: 'Plano Saúde Exemplo', number: '000123456' },
    conditions: ['Hipertensão', 'Diabetes tipo 2', 'Artrose nos joelhos'],
    allergies: ['Penicilina', 'Iodo'],
    mobility: 'Anda com bengala dentro de casa; precisa de apoio no banho e na escada.',
    personality: 'Conversadeira, gosta de rádio e de novela. Fica ansiosa quando muda a rotina.',
    coverage: [{ days: [0, 1, 2, 3, 4, 5, 6], from: '07:00', to: '19:00' }],
    routine: { wakeUp: '06:30', bedtime: '21:30' },
  })
  // O mesmo texto de novo devolve o fato que já existe.
  for (const text of [
    'Prefere tomar os remédios com suco de laranja',
    'Não gosta de banho frio',
    'Fica mais tranquila com o rádio ligado baixinho à tarde',
  ]) {
    await call(carla, 'POST', `${P}/facts`, { id: randomUUID(), text })
  }
}

const CONTACTS = [
  { kind: 'family', name: 'Rafael Menezes', phone: '(11) 90000-0002', note: 'Filho; ligar primeiro' },
  { kind: 'doctor', name: 'Dra. Helena Duarte', phone: '(11) 5550-0101', note: 'Geriatra' },
  { kind: 'emergency', name: 'SAMU', phone: '192' },
  { kind: 'health_plan', name: 'Central do plano', phone: '0800 555 0102' },
  { kind: 'pharmacy', name: 'Farmácia do bairro', phone: '(11) 5550-0103', note: 'Entrega até as 22h' },
]

const medication = (name, strength, form, schedule, extra = {}) => ({
  name, strength, form, amount: 1, route: 'oral', schedule, days: EVERY_DAY, condition: 'none',
  duration: { kind: 'continuous' }, prescribedBy: 'Dra. Helena Duarte', ...extra,
})
const fixed = (...times) => ({ kind: 'fixed', times })

const MEDICATIONS = [
  medication('Omeprazol', '20 mg', 'capsule', fixed('07:00'), { condition: 'fasting' }),
  medication('Losartana', '50 mg', 'tablet', fixed('08:00')),
  medication('Metformina', '850 mg', 'tablet', fixed('08:00', '20:00'), { condition: 'after_meal' }),
  medication('Sinvastatina', '20 mg', 'tablet', fixed('21:00')),
  medication('Colírio lubrificante', '1 gota em cada olho', 'drops',
    { kind: 'interval', everyHours: 8, startsAt: '06:00' }, { route: 'topical' }),
  medication('Dipirona', '500 mg', 'tablet',
    { kind: 'as_needed', reason: 'Dor ou febre', minIntervalHours: 6, maxPerDay: 4 }),
]

const routine = (type, name, time, extra = {}) =>
  ({ type, name, timing: { kind: 'fixed', time }, recurrence: EVERY_DAY, ...extra })

const ROUTINES = [
  routine('vitals', 'Medir glicemia', '06:45', {
    instructions: 'Em jejum, antes do café.', vitals: { measure: ['glucose'], critical: {} },
  }),
  routine('meal', 'Café da manhã', '07:30'),
  routine('vitals', 'Medir pressão', '08:30', {
    instructions: 'Sentada, depois de 5 minutos de descanso.',
    vitals: { measure: ['pressure'], critical: { pressure: { max: 180, diastolic: 110 } } },
  }),
  routine('bath', 'Banho', '09:00', { instructions: 'Com cadeira de banho e água morna.' }),
  routine('meal', 'Almoço', '12:00'),
  routine('meal', 'Lanche da tarde', '15:30'),
  routine('walk', 'Caminhada', '16:30', {
    timing: { kind: 'window', from: '16:30', to: '17:30' },
    recurrence: { kind: 'weekdays', days: [1, 3, 5] },
    instructions: 'Quinze minutos no quintal, com a bengala.',
  }),
  routine('meal', 'Jantar', '19:00'),
]

/** Os itens criados, pelo id, com o que foi enviado. */
async function createPlan(owner, P, medications, routines) {
  const items = {}
  for (const [path, inputs] of [['medications', medications], ['routines', routines]]) {
    for (const input of inputs) {
      const created = await call(owner, 'POST', `${P}/plan/${path}`, { input })
      items[created.id] = input
    }
  }
  return items
}

const MENU = {
  'Café da manhã': ['Pão com queijo branco e mamão', 'Mingau de aveia com banana', 'Tapioca com ovo mexido'],
  'Almoço': ['Arroz, feijão, frango desfiado e abobrinha', 'Purê de batata, carne moída e cenoura', 'Peixe assado, arroz e legumes'],
  'Lanche da tarde': ['Iogurte natural com aveia', 'Banana amassada com canela', 'Chá com torrada'],
  'Jantar': ['Sopa de legumes com frango', 'Canja', 'Omelete com arroz e chuchu'],
}
const ACCEPTED = ['all', 'all', 'threeQuarters', 'all', 'half']
// Alguns fora da faixa normal (até 139 por 89 e de 70 a 140), nenhum crítico.
const PRESSURES = [[124, 78], [131, 82], [152, 94], [128, 80], [118, 76], [146, 92], [135, 84], [166, 98]]
const GLUCOSES = [104, 118, 96, 162, 110, 99, 148, 121]

const NOT_DONE = {
  '5|Sinvastatina|21:00': 'Já estava dormindo.',
  '4|Caminhada|16:30': 'Chovia muito.',
  '3|Banho|09:00': 'Estava indisposta; ficou só com a higiene.',
  '2|Metformina|20:00': 'Recusou: estava enjoada depois do jantar.',
  '1|Jantar|19:00': 'Sem apetite.',
}
const UNRECORDED = ['6|Lanche da tarde|15:30', '2|Almoço|12:00']

function recordData(input, daysAgo) {
  if (input.strength) return { type: 'medication', dose: input.strength }
  if (input.type === 'meal') {
    return { type: 'meal', food: MENU[input.name][daysAgo % 3], accepted: ACCEPTED[daysAgo % 5], fluidsMl: 200 }
  }
  if (input.type === 'bath') return { type: 'bath', kind: 'shower' }
  if (input.type !== 'vitals') return { type: input.type }
  const [systolic, diastolic] = PRESSURES[daysAgo]
  return input.vitals.measure.includes('pressure')
    ? { type: 'vitals', systolic, diastolic }
    : { type: 'vitals', glucose: GLUCOSES[daysAgo] }
}

/**
 * As tarefas com hora dos últimos 7 dias e de hoje, até agora. O plano acabou de nascer, então os horários vêm
 * do mesmo dia da semana daqui a 14 dias.
 */
async function pastSlots(carla, P, items) {
  const slots = []
  for (let daysAgo = 7; daysAgo >= 0; daysAgo -= 1) {
    const date = addDays(today, -daysAgo)
    const tasks = await call(carla, 'GET', `${P}/tasks?date=${addDays(date, 14)}`)
    for (const task of tasks.filter(({ time }) => time)) {
      const itemId = task.id.split('|')[0]
      const input = items[itemId]
      const at = instant(date, task.time) + ((slots.length * 7) % 20) * MINUTE
      const key = `${daysAgo}|${input.name}|${task.time}`
      // A dose "a cada X horas" só existe a partir do dia em que o remédio entrou no plano.
      const exists = daysAgo === 0 || input.schedule?.kind !== 'interval'
      if (exists && at < now - MINUTE && !UNRECORDED.includes(key)) {
        slots.push({ taskId: `${itemId}|${date}|${task.time}`, input, daysAgo, at, reason: NOT_DONE[key] })
      }
    }
  }
  return slots
}

function sendRecord(author, P, at, data, extra = {}) {
  return call(author, 'POST', `${P}/records`, {
    id: randomUUID(), status: 'done', at: iso(at), createdAt: iso(Date.now()), data, ...extra,
  })
}

/** Cada registro é de quem estava no turno; antes disso, da responsável, que pode lançar o que passou de 24 horas. */
async function recordHistory({ carla, joana, sueli }, P, items) {
  const authorAt = (at) => (at >= currentStart ? joana : at >= previousStart ? sueli : carla)
  const slots = await pastSlots(carla, P, items)
  const refused = slots.find(({ at, input, reason }) => authorAt(at) === sueli && input.strength && !reason)
  if (refused) refused.reason = 'Dormia profundamente; preferi não acordar.'
  for (const { taskId, input, daysAgo, at, reason } of slots) {
    await sendRecord(authorAt(at), P, at, recordData(input, daysAgo), {
      taskId, ...(reason && { status: 'notDone', reason }),
    })
  }

  const dipirona = Object.keys(items).find((id) => items[id].name === 'Dipirona')
  const asNeeded = (author, at, note) => sendRecord(author, P, at, { type: 'medication', dose: '500 mg' }, {
    taskId: `${dipirona}|${localDate(at)}`, note,
  })
  const fall = instant(addDays(today, -3), '10:40')
  await sendRecord(carla, P, fall, {
    type: 'incident', category: 'fall', severity: 'moderate',
    description: 'Escorregou no tapete do quarto e caiu sentada.',
    actionTaken: 'Ajudei a levantar; sem ferimento aparente. O tapete foi retirado.',
  })
  await asNeeded(carla, fall + 20 * MINUTE, 'Dor no quadril depois da queda.')
  const night = previousStart + 3 * HOUR
  await sendRecord(sueli, P, night, {
    type: 'incident', category: 'unwell', severity: 'mild',
    description: 'Ficou tonta ao levantar para ir ao banheiro.',
    actionTaken: 'Sentei-a na cama, ofereci água e medi a pressão: 118 por 76.',
  })
  await asNeeded(sueli, night + 20 * MINUTE, 'Dor de cabeça.')
  await sendRecord(sueli, P, currentStart - 30 * MINUTE, { type: 'sleep', hours: 6.5, wakeUps: 2 })
  const lately = (currentStart + now) / 2
  await sendRecord(joana, P, lately, { type: 'mood', mood: 'cheerful' })
  await sendRecord(joana, P, lately, { type: 'other' }, {
    note: 'Recebeu a visita da vizinha e ficou animada, conversando bastante.',
  })
  return slots.length + 7
}

const startShift = (caregiver, P, id, startedAt) => call(caregiver, 'POST', `${P}/shifts/start`, {
  id, startedAt: iso(startedAt), createdAt: iso(Date.now()),
})

const schedule = (carla, P, caregiver, start, extra = {}) => call(carla, 'POST', `${P}/shifts`, {
  caregiverId: caregiver.id, start: iso(start), end: iso(start + 12 * HOUR), repeat: { kind: 'none' }, ...extra,
})

/** Sueli fez o turno anterior, fora da escala; Joana está no de agora, que a escala previa. */
async function openShifts({ carla, joana, sueli }, P) {
  await schedule(carla, P, joana, currentStart)
  const previous = randomUUID()
  await startShift(sueli, P, previous, previousStart)
  await startShift(joana, P, randomUUID(), currentStart)
  return previous
}

async function handOff({ joana, sueli }, P, shiftId) {
  await call(sueli, 'POST', `${P}/shifts/${shiftId}/end`, {
    endedAt: iso(currentStart),
    createdAt: iso(Date.now()),
    handoff: {
      id: randomUUID(),
      note: 'Noite agitada no começo, depois dormiu bem. O colírio está no fim: pedi na Reposição.',
    },
  })
  // O servidor pode ter encerrado o turno antes: aí a passagem fica com o id dele.
  const { id } = await call(joana, 'GET', `${P}/handoffs/to-receive`)
  await call(joana, 'POST', `${P}/handoffs/${id}/read`, { readAt: iso(Date.now()) })
}

/** Dias alternados entre as duas até o dia 5; do dia 7 em diante, os dias sem a Joana ficam vagos. */
async function planSchedule({ carla, joana, sueli }, P) {
  const morning = (days) => instant(addDays(today, days), '07:00')
  const confirm = (caregiver, shift, scope) =>
    call(caregiver, 'POST', `${P}/shifts/${shift.id}/confirm`, { scope })
  const series = await schedule(carla, P, joana, morning(2), {
    repeat: { kind: 'rotation', hoursOn: 12, hoursOff: 36 }, until: addDays(today, 13), note: 'Plantão diurno 12x36',
  })
  await confirm(joana, series[0], 'following')
  for (const days of [1, 5]) {
    const [shift] = await schedule(carla, P, sueli, morning(days))
    await confirm(sueli, shift, 'this')
  }
  await schedule(carla, P, sueli, morning(3), { note: 'Cobre a folga da Joana' })
  await call(sueli, 'POST', `${P}/shift-requests`, {
    id: randomUUID(), start: iso(morning(7)), end: iso(morning(7) + 12 * HOUR),
  })
}

async function askQuestions({ carla, joana, sueli }, P) {
  const ask = (author, text) => call(author, 'POST', `${P}/questions`, { id: randomUUID(), text })
  const answered = await ask(sueli, 'Se ela acordar de madrugada com dor, posso dar a dipirona?')
  await call(carla, 'POST', `${P}/questions/${answered.id}/answer`, {
    text: 'Pode, respeitando o intervalo de 6 horas. Anote o horário, por favor.',
  })
  await ask(joana, 'Ela pode comer fruta no lanche da tarde em vez de biscoito?')
}

async function fillSupplies({ carla, rafael, joana, sueli }, P, items) {
  const add = (author, title, extra) =>
    call(author, 'POST', `${P}/supplies`, { id: randomUUID(), title, ...extra })
  const act = (member, supply, action) => call(member, 'POST', `${P}/supplies/${supply.id}/${action}`)
  const eyeDrops = Object.keys(items).find((id) => items[id].name === 'Colírio lubrificante')
  await add(sueli, 'Colírio lubrificante', { urgent: true, medicationId: eyeDrops, notes: 'O frasco acaba hoje.' })
  await add(joana, 'Sabonete líquido neutro', { quantity: '1 frasco' })
  const diapers = await add(joana, 'Fraldas geriátricas tamanho M', { quantity: '2 pacotes' })
  await act(rafael, diapers, 'claim')
  const strips = await add(carla, 'Fitas de glicemia', { quantity: '1 caixa com 50' })
  await act(carla, strips, 'claim')
  await act(carla, strips, 'complete')
}

const createReport = (carla, P) => call(carla, 'POST', `${P}/reports`, {
  // Só com os dados: semear nunca chama o modelo.
  id: randomUUID(), type: 'doctor', from: addDays(today, -7), to: today, withoutAi: true, allowIncomplete: true,
})

const JOSE_PLAN = [
  [medication('Anlodipino', '5 mg', 'tablet', fixed('08:00'), { prescribedBy: undefined })],
  [routine('meal', 'Almoço', '12:00')],
]

async function seed() {
  const people = await createPeople()
  const { carla, rafael, maria, jose } = people
  const P = `/patients/${maria.id}`
  await attempt('ficha e memória', () => fillProfile(carla, P))
  for (const contact of CONTACTS) {
    await attempt(`contato ${contact.name}`, () => call(carla, 'POST', `${P}/contacts`, contact))
  }
  const items = await createPlan(carla, P, MEDICATIONS, ROUTINES)
  await attempt('plano do Seu José', () => createPlan(rafael, `/patients/${jose.id}`, ...JOSE_PLAN))
  const previousShift = await attempt('turnos de ontem e de hoje', () => openShifts(people, P))
  const records = await attempt('registros dos últimos dias', () => recordHistory(people, P, items))
  if (previousShift) await attempt('passagem de turno', () => handOff(people, P, previousShift))
  await attempt('escala das próximas duas semanas', () => planSchedule(people, P))
  await attempt('dúvidas', () => askQuestions(people, P))
  await attempt('reposição', () => fillSupplies(people, P, items))
  await attempt('relatório', () => createReport(carla, P))
  return records ?? 0
}

requireLocalOrOwnPassword()
if (await alreadySeeded()) {
  console.log(`Já semeado: ${CARLA_EMAIL} entra em ${API}. Nada foi criado.`)
  process.exit(0)
}

const records = await seed()
console.log(`Semeado em ${API}: ${MEDICATIONS.length} remédios, ${ROUTINES.length} rotinas, ${records} registros.`)
const shownPassword = PASSWORD === DEV_PASSWORD ? PASSWORD : 'a de ZELAR_SEED_PASSWORD'
console.log(`Contas (senha ${shownPassword}): ${CARLA_EMAIL}, rafael@exemplo.com, joana@exemplo.com, sueli@exemplo.com`)
console.log('Os cuidados (restrições e protocolos) do plano não têm rota de criação: ficaram de fora.')
for (const item of skipped) console.log(`Pulado: ${item}`)
