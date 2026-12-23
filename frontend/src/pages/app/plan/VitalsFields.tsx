import type { Limits, VitalKind } from '../../../api/plan.ts'
import { limitsText, VITAL_LABELS } from '../../../utils/planText.ts'
import { toOptions } from '../../../utils/radio.ts'
import LimitField from './LimitField.tsx'
import MultiChips from './MultiChips.tsx'
import Notice from './Notice.tsx'
import styles from './PlanForm.module.css'
import { defaultLimits, type RoutineDraft } from './routineDraft.ts'

type VitalsFieldsProps = {
  draft: RoutineDraft
  onChange: (patch: Partial<RoutineDraft>) => void
}

const MEASURES = toOptions(VITAL_LABELS)

// Os limites de cada medida, na ordem em que aparecem.
const LIMIT_FIELDS: Record<VitalKind, [side: keyof Limits, text: string][]> = {
  pressure: [
    ['max', 'alta a partir de (máxima)'],
    ['diastolic', 'alta a partir de (mínima)'],
  ],
  glucose: [
    ['min', 'abaixo de'],
    ['max', 'acima de'],
  ],
  saturation: [['min', 'abaixo de']],
  temperature: [
    ['min', 'abaixo de'],
    ['max', 'acima de'],
  ],
  weight: [
    ['min', 'abaixo de'],
    ['max', 'acima de'],
  ],
}

// O que medir e a faixa crítica de cada medida. Enquanto os valores forem os
// padrão, o aviso pede a confirmação do médico.
export default function VitalsFields({ draft, onChange }: VitalsFieldsProps) {
  const { measure, critical } = draft
  const isDefault = measure.every(
    (kind) =>
      JSON.stringify(critical[kind] ?? {}) ===
      JSON.stringify(defaultLimits(kind)),
  )

  return (
    <>
      <MultiChips
        label="O que medir"
        options={MEASURES}
        values={measure}
        onChange={(values) =>
          onChange({
            measure: values,
            critical: Object.fromEntries(
              values.map((kind) => [
                kind,
                critical[kind] ?? defaultLimits(kind),
              ]),
            ),
          })
        }
      />
      {measure.length > 0 && (
        <>
          {isDefault && (
            <Notice title="Valores padrão. Confirme com o médico.">
              {measure
                .map((kind) => limitsText(kind, defaultLimits(kind)))
                .join(', ')}
              .
            </Notice>
          )}
          <div className={styles.pair}>
            {measure.flatMap((kind) =>
              LIMIT_FIELDS[kind].map(([side, text]) => (
                <LimitField
                  key={`${kind}-${side}`}
                  label={`${VITAL_LABELS[kind]} ${text}`}
                  value={critical[kind]?.[side]}
                  onChange={(value) =>
                    onChange({
                      critical: {
                        ...critical,
                        [kind]: { ...critical[kind], [side]: value },
                      },
                    })
                  }
                />
              )),
            )}
          </div>
        </>
      )}
    </>
  )
}
