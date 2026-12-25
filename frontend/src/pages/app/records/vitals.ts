import type { VitalsData, VitalsRange } from '../../../api/records.ts'

export type VitalLevel = 'ok' | 'low' | 'high' | 'critical'

type VitalField = keyof Omit<VitalsData, 'type'>

export function vitalLevel(
  value: number | undefined,
  range?: VitalsRange,
): VitalLevel {
  if (value === undefined || !range) return 'ok'
  const [min, max] = range.critical ?? [null, null]
  // O limite da faixa crítica já conta (contrato das faixas).
  if ((min !== null && value < min) || (max !== null && value >= max)) {
    return 'critical'
  }
  if (value < range.normal[0]) return 'low'
  return value > range.normal[1] ? 'high' : 'ok'
}

export const hasVitals = (data: VitalsData) =>
  [
    data.systolic,
    data.diastolic,
    data.glucose,
    data.temperature,
    data.saturation,
    data.weight,
  ].some((value) => value !== undefined)

// Texto da confirmação antes de gravar um valor em faixa crítica.
export function criticalText(
  data: VitalsData,
  ranges: Record<string, VitalsRange>,
) {
  const critical = (field: VitalField) =>
    vitalLevel(data[field], ranges[field]) === 'critical'
  const parts: string[] = []
  if (critical('systolic') || critical('diastolic')) {
    parts.push(`Pressão ${data.systolic ?? '?'} por ${data.diastolic ?? '?'}`)
  }
  if (critical('glucose')) parts.push(`Glicose ${data.glucose}`)
  if (critical('temperature')) parts.push(`Temperatura ${data.temperature}`)
  if (critical('saturation')) parts.push(`Saturação ${data.saturation}%`)
  return parts.join('; ')
}
