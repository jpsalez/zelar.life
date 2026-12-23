// Simulado até o back-end existir: as funções já têm a assinatura da API real,
// então só o corpo delas muda na integração.
import type { Patient } from './care.ts'

export type AgentAction = {
  agent: string
  summary: string
  details: string[]
  source?: { label: string; to: string }
}

export type PlanChange = { title: string; before: string; after: string }

export type Reply = {
  text: string
  record?: { title: string; detail: string }
} & (
  | { kind?: undefined }
  | { kind: 'confirm'; change: PlanChange }
  | { kind: 'choice'; question: string; options: string[] }
  | { kind: 'no-permission'; suggestion: string }
) & { action?: AgentAction }

// `resolved` guarda o que a pessoa fez no cartão da mensagem (confirmou,
// escolheu uma opção...), para a conversa continuar igual ao voltar à tela.
export type Message = {
  id: string
  from: 'person' | 'assistant'
  createdAt: string
  failed?: boolean
  resolved?: string
} & Reply

const medications = [
  'Losartana 50 mg',
  'Metformina 850 mg',
  'Sinvastatina 20 mg',
]

const conversations: Record<string, Message[]> = {}

const delay = () => new Promise((resolve) => setTimeout(resolve, 900))

export async function getConversation(patientId: string) {
  return conversations[patientId] ?? []
}

export function saveConversation(patientId: string, messages: Message[]) {
  conversations[patientId] = messages
}

export async function confirmChange(_patientId: string, _messageId: string) {
  await delay()
}

export async function suggestToResponsible(
  _patientId: string,
  _question: string,
) {
  await delay()
}

export async function sendMessage(
  patient: Patient,
  text: string,
  inShift: boolean,
): Promise<Reply> {
  await delay()
  if (!navigator.onLine) throw new Error('offline')

  const lower = text.toLowerCase()
  const medication = medications.find((name) =>
    lower.includes(name.split(' ')[0].toLowerCase()),
  )
  const time = new Date().toLocaleTimeString('pt-BR', {
    hour: '2-digit',
    minute: '2-digit',
  })

  if (lower.includes('mude') && medication) {
    if (patient.role !== 'responsible') {
      return {
        kind: 'no-permission',
        text: 'Entendi o pedido, mas não posso salvar essa mudança.',
        suggestion: `Posso mudar a ${medication} para 2 vezes ao dia?`,
      }
    }
    return {
      kind: 'confirm',
      text: 'Posso fazer essa alteração no plano. Confira antes de confirmar.',
      change: {
        title: medication,
        before: '1 vez ao dia (08:00)',
        after: '2 vezes ao dia (08:00 e 20:00)',
      },
      action: {
        agent: 'Agente de registro',
        summary: `Salvou a alteração de ${medication} no plano`,
        details: ['Fonte: sua mensagem'],
      },
    }
  }
  if (lower.includes('dei') && /rem[eé]dio/.test(lower) && !medication) {
    return {
      kind: 'choice',
      text: 'Posso registrar para você.',
      question: 'Qual remédio?',
      options: medications,
    }
  }
  if (medication) {
    // Sem turno também se grava, com a marca (contrato 3.4).
    const marks = [
      !inShift && 'fora do turno',
      patient.role === 'family' && 'registrado por familiar',
    ]
    const detail = [`Dada às ${time}`, ...marks].filter(Boolean).join(' · ')
    return {
      text: `Registrei ${medication}, dada às ${time}.`,
      record: { title: medication, detail },
      action: {
        agent: 'Agente de registro',
        summary: `Salvou ${medication}, dada às ${time}`,
        details: ['Fonte: sua mensagem'],
      },
    }
  }
  if (lower.includes('ontem')) {
    return {
      text: `Ontem ${patient.name} tomou todos os remédios no horário. A pressão ficou em 13 por 8 de manhã e a noite foi tranquila.`,
      action: {
        agent: 'Agente de consulta',
        summary: 'Consultou os registros de ontem',
        details: [],
        source: { label: 'Registros de ontem', to: '/tarefas' },
      },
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
