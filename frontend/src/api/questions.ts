import { api } from './http.ts'

export type Question = {
  id: string
  text: string
  by: string
  createdAt: string
  answer: { text: string; by: string; at: string } | null
}

export const listQuestions = (patientId: string) =>
  api<Question[]>(`/patients/${patientId}/questions`)
