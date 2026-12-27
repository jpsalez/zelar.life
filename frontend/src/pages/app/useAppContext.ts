import { useOutletContext } from 'react-router'
import type { User } from '../../api/auth.ts'
import type { Patient } from '../../api/care.ts'
import type { Emergency } from '../../api/emergency.ts'

export type Shift = { startedAt: string }
export type ActiveShift = Shift & { id: string; patientId: string }

export type AppContext = {
  user: User
  patients: Patient[]
  patient: Patient
  selectPatient: (id: string) => void
  today: string // no fuso do paciente; vira à meia-noite
  revision: number // muda quando algo foi gravado, para buscar de novo
  shift: Shift | null // o turno, se for do paciente atual
  activeShift: ActiveShift | null
  shiftElsewhere: string | null // nome de quem tem o turno, se for outro
  startShiftFor: (patientId: string) => void
  startShift: () => void
  requestEndShift: () => void // leva à passagem, onde se confirma
  refreshShift: () => void
  refreshSummary: () => void
  pendingCount: number // avisos que precisam de você
  openTalk: (message?: string) => void // fala ou escreve na própria tela
  callEmergency: () => void
  checkEmergency: () => void // mostra a que o servidor disparou
  // Sem internet, a regra fixa dispara no aparelho; o id é o da mensagem,
  // quando nasce de uma.
  raiseEmergency: (
    draft: Pick<Emergency, 'reason' | 'source'>,
    messageId?: string,
  ) => void
}

// O que o cadastro usa; é o único que abre sem nenhum paciente.
export type NewPatientContext = Pick<
  AppContext,
  'user' | 'patients' | 'selectPatient'
>

export function useAppContext() {
  return useOutletContext<AppContext>()
}
