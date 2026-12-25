import { api } from './http.ts'

// `version` 0: nada guardado.
export type Memory = { text: string; version: number }

export const MEMORY_MAX_LENGTH = 2000

export const getMemory = (patientId: string) =>
  api<Memory>(`/patients/${patientId}/memory`)

export const saveMemory = (patientId: string, memory: Memory) =>
  api<Memory>(`/patients/${patientId}/memory`, { method: 'PUT', body: memory })
