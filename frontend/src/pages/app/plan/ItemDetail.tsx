import {
  canDeletePlanItem,
  isMedication,
  type Medication,
  type Routine,
} from '../../../api/plan.ts'
import FormError from '../../../components/FormError.tsx'
import { useAction } from '../../../hooks/useAction.ts'
import {
  CONDITION_LABELS,
  daysText,
  describeMedication,
  describeRoutine,
  formatDate,
  hoursText,
  joinList,
  limitsText,
  quantityText,
  ROUTE_LABELS,
  VITAL_LABELS,
} from '../../../utils/planText.ts'
import styles from './ItemDetail.module.css'
import RunningLow from './RunningLow.tsx'

type Fact = [label: string, value: string | undefined]

function scheduleFacts({ schedule, days }: Medication): Fact[] {
  switch (schedule.kind) {
    case 'fixed':
      return [
        [
          'Horário',
          `${joinList(schedule.times.toSorted())}, ${daysText(days)}`,
        ],
      ]
    case 'interval':
      return [
        [
          'Horário',
          `A cada ${hoursText(schedule.everyHours)}, a partir das ${schedule.startsAt}, ${daysText(days)}`,
        ],
      ]
    case 'as_needed':
      return [
        ['Para quê', schedule.reason],
        ['Mínimo entre doses', hoursText(schedule.minIntervalHours)],
        ['Máximo por dia', String(schedule.maxPerDay)],
      ]
  }
}

function medicationFacts(medication: Medication): Fact[] {
  const { schedule, condition, duration } = medication
  return [
    ['Dose', quantityText(medication)],
    ['Via', ROUTE_LABELS[medication.route]],
    ...scheduleFacts(medication),
    [
      'Junto com a comida',
      condition === 'none' ? undefined : CONDITION_LABELS[condition],
    ],
    [
      'Até quando',
      duration.kind === 'continuous'
        ? 'Uso contínuo'
        : formatDate(duration.until),
    ],
    [
      'Atrasada depois de',
      schedule.kind === 'as_needed'
        ? undefined
        : `${medication.lateToleranceMinutes} minutos`,
    ],
    ['Receitado por', medication.prescribedBy],
    ['Observações', medication.notes],
  ]
}

function routineFacts(routine: Routine): Fact[] {
  const { timing, recurrence, vitals } = routine
  return [
    [
      'Quando',
      `${timing.kind === 'fixed' ? timing.time : `Entre ${timing.from} e ${timing.to}`}, ${daysText(recurrence)}`,
    ],
    [
      'O que medir',
      vitals && joinList(vitals.measure.map((kind) => VITAL_LABELS[kind])),
    ],
    [
      'Avisa a família',
      vitals &&
        vitals.measure
          .map((kind) => limitsText(kind, vitals.critical[kind] ?? {}))
          .join('; '),
    ],
    ['Atrasada depois de', `${routine.lateToleranceMinutes} minutos`],
    ['Instruções', routine.instructions],
  ]
}

// A mudança agendada, numa frase.
function upcomingText({ upcoming }: Medication | Routine) {
  if (!upcoming) return undefined
  const when = formatDate(upcoming.effectiveFrom)
  if (upcoming.status === 'suspended') return `Suspensa a partir de ${when}`
  const next =
    'strength' in upcoming
      ? describeMedication(upcoming)
      : describeRoutine(upcoming)
  return `A partir de ${when}: ${next}`
}

type ItemDetailProps = {
  item: Medication | Routine
  canEdit: boolean
  onEdit: () => void
  onSuspend: () => void
  onDelete: () => void
  onReactivate: () => Promise<void>
}

// O detalhe de uma medicação ou rotina, com as ações do responsável e, no
// remédio, o "Está acabando" de qualquer membro.
export default function ItemDetail({
  item,
  canEdit,
  onEdit,
  onSuspend,
  onDelete,
  onReactivate,
}: ItemDetailProps) {
  const reactivate = useAction(onReactivate)
  const suspended = item.status === 'suspended'
  const scheduled: Fact = ['Mudança agendada', upcomingText(item)]
  // A de um dia só, quem criou também apaga, sem prazo.
  const ownDay = !isMedication(item) && item.canEdit === true
  const canDelete = ownDay || (canEdit && canDeletePlanItem(item))
  const facts = [
    ...(isMedication(item) ? medicationFacts(item) : routineFacts(item)),
    scheduled,
  ].filter((fact): fact is [string, string] => fact[1] !== undefined)

  return (
    <div className={styles.detail}>
      <dl className={styles.facts}>
        {suspended && (
          <div>
            <dt>Suspensa</dt>
            <dd>{item.suspendedReason}</dd>
          </div>
        )}
        {facts.map(([label, value]) => (
          <div key={label}>
            <dt>{label}</dt>
            <dd>{value}</dd>
          </div>
        ))}
      </dl>
      {(canEdit || canDelete || isMedication(item)) && (
        <div className={styles.actions}>
          <FormError message={reactivate.error} />
          {canEdit && (
            <button type="button" className="button" onClick={onEdit}>
              Editar
            </button>
          )}
          {canEdit && suspended && (
            <button
              type="button"
              className="button button-secondary"
              disabled={reactivate.pending}
              onClick={reactivate.run}
            >
              Reativar
            </button>
          )}
          {canEdit && !suspended && (
            <button
              type="button"
              className="button button-secondary"
              onClick={onSuspend}
            >
              Suspender
            </button>
          )}
          {isMedication(item) && <RunningLow medication={item} />}
          {canDelete && (
            <button
              type="button"
              className={`text-action ${styles.delete}`}
              onClick={onDelete}
            >
              Excluir
            </button>
          )}
        </div>
      )}
    </div>
  )
}
