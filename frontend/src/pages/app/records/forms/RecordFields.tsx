import type { RecordData, VitalsRange } from '../../../../api/records.ts'
import BathForm from './BathForm.tsx'
import ExerciseForm from './ExerciseForm.tsx'
import IncidentForm from './IncidentForm.tsx'
import MealForm from './MealForm.tsx'
import MedicationForm from './MedicationForm.tsx'
import SleepForm from './SleepForm.tsx'
import VitalsForm from './VitalsForm.tsx'

type RecordFieldsProps = {
  data: RecordData
  ranges: Record<string, VitalsRange>
  onChange: (data: RecordData) => void
}

// Os campos do formulário do tipo de registro.
export default function RecordFields({
  data,
  ranges,
  onChange,
}: RecordFieldsProps) {
  switch (data.type) {
    case 'medication':
      return <MedicationForm data={data} onChange={onChange} />
    case 'meal':
      return <MealForm data={data} onChange={onChange} />
    case 'bath':
      return <BathForm data={data} onChange={onChange} />
    case 'vitals':
      return <VitalsForm data={data} ranges={ranges} onChange={onChange} />
    case 'exercise':
      return <ExerciseForm data={data} onChange={onChange} />
    case 'sleep':
      return <SleepForm data={data} onChange={onChange} />
    case 'incident':
      return <IncidentForm data={data} onChange={onChange} />
    case 'mood':
      return null
  }
}
