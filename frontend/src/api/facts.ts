import { api } from './http.ts'
import { createOnce } from './intent.ts'

// Uma coisa que o Zelar sabe do paciente, com quem contou.
export type Fact = {
  id: string
  text: string
  by: string
  createdAt: string
  version: number
  canEdit: boolean
}

export const FACT_MAX_LENGTH = 300

const base = (patientId: string) => `/patients/${patientId}/facts`

export const listFacts = (patientId: string) => api<Fact[]>(base(patientId))

export const addFact = (patientId: string, text: string) =>
  createOnce(`${base(patientId)}:${text}`, (id) =>
    api(base(patientId), { method: 'POST', body: { id, text } }),
  )

export const updateFact = (
  patientId: string,
  { id, text, version }: Pick<Fact, 'id' | 'text' | 'version'>,
) =>
  api(`${base(patientId)}/${id}`, {
    method: 'PUT',
    body: { text, version },
  })

export const deleteFact = (patientId: string, id: string) =>
  api(`${base(patientId)}/${id}`, { method: 'DELETE' })
