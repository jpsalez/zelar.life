import type { OutboxItem } from '../../../offline/outbox.ts'

export const KINDS: Record<OutboxItem['kind'], string> = {
  record: 'Registro',
  emergency: 'Emergência',
  assistant_message: 'Mensagem ao assistente',
  supply: 'Reposição',
  shift: 'Turno',
  audio: 'Áudio',
}
