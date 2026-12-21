// Simulado até o back-end existir: as funções já têm a assinatura da API real,
// então só o corpo delas muda na integração.

export type Role = 'caregiver' | 'responsible' | 'family'

export type Patient = { id: string; name: string; role: Role }

export type Summary = { pending: number; late: number; unread: number }

export type Reply = { text: string; record?: { title: string; detail: string } }

export const ROLE_LABELS: Record<Role, string> = {
  caregiver: 'Cuidador',
  responsible: 'Familiar responsável',
  family: 'Familiar',
}

const patients: Patient[] = [
  { id: 'maria', name: 'Dona Maria', role: 'responsible' },
  { id: 'jose', name: 'Seu José', role: 'caregiver' },
]

const summaries: Record<string, Summary> = {
  maria: { pending: 3, late: 1, unread: 2 },
  jose: { pending: 2, late: 0, unread: 1 },
}

const medications = [
  'Losartana 50 mg',
  'Metformina 850 mg',
  'Sinvastatina 20 mg',
]

const thinkingDelay = () => new Promise((resolve) => setTimeout(resolve, 900))

export function getPatients() {
  return patients
}

export function getSummary(patientId: string) {
  return summaries[patientId]
}

export async function sendMessage(patient: Patient, text: string) {
  await thinkingDelay()
  const lower = text.toLowerCase()
  const medication = medications.find((name) =>
    lower.includes(name.split(' ')[0].toLowerCase()),
  )
  const time = new Date().toLocaleTimeString('pt-BR', {
    hour: '2-digit',
    minute: '2-digit',
  })

  if (medication) {
    return {
      text: 'Anotado!',
      record: { title: medication, detail: `Dada às ${time}` },
    } satisfies Reply
  }
  if (lower.includes('ontem')) {
    return {
      text: `Ontem ${patient.name} tomou todos os remédios no horário. A pressão ficou em 13 por 8 de manhã e a noite foi tranquila.`,
    }
  }
  if (lower.includes('falta')) {
    return {
      text: 'Ainda faltam a metformina das 12:00, o almoço e a caminhada das 16:00.',
    }
  }
  if (lower.includes('como')) {
    return {
      text: `${patient.name} está bem hoje: tomou o café, os remédios da manhã e a pressão está normal. A metformina das 12:00 está atrasada.`,
    }
  }
  return {
    text: `Recebi. Quando o assistente estiver conectado, vou responder com base no histórico de ${patient.name}.`,
  }
}
