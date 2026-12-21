import type { VitalsData, VitalsRange } from '../../../../api/records.ts'
import NumberField from './NumberField.tsx'
import styles from './forms.module.css'

type VitalsFormProps = {
  data: VitalsData
  ranges: Record<string, VitalsRange>
  onChange: (data: VitalsData) => void
}

export default function VitalsForm({
  data,
  ranges,
  onChange,
}: VitalsFormProps) {
  const field = (key: keyof Omit<VitalsData, 'type'>) => ({
    value: data[key],
    range: ranges[key],
    onChange: (value: number | undefined) =>
      onChange({ ...data, [key]: value }),
  })

  return (
    <>
      <div className={styles.pressure}>
        <NumberField
          label="Pressão máxima"
          unit="mmHg"
          {...field('systolic')}
        />
        <span aria-hidden>/</span>
        <NumberField
          label="Pressão mínima"
          unit="mmHg"
          {...field('diastolic')}
        />
      </div>
      <NumberField label="Glicemia" unit="mg/dL" {...field('glucose')} />
      <NumberField label="Temperatura" unit="°C" {...field('temperature')} />
      <NumberField label="Saturação" unit="%" {...field('saturation')} />
      <NumberField label="Peso" unit="kg" {...field('weight')} />
    </>
  )
}
