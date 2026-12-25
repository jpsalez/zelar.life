import { api } from './http.ts'

export type Account = {
  id: string
  text: string
  at: string
  involved?: string
  author: string
}

export const listAccounts = (patientId: string) =>
  api<Account[]>(`/patients/${patientId}/accounts`)
