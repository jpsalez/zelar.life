import { ChevronDown, ChevronRight } from 'lucide-react'
import { useState } from 'react'
import type { Supply } from '../../../api/supplies.ts'
import { formatMoment } from '../../../utils/date.ts'
import { useAppContext } from '../useAppContext.ts'
import styles from './Supplies.module.css'
import { whoOf } from './who.ts'

// O que chegou nos últimos 7 dias, recolhido no fim da lista.
export default function DoneSupplies({ supplies }: { supplies: Supply[] }) {
  const { patient, user } = useAppContext()
  const [open, setOpen] = useState(false)
  if (supplies.length === 0) return null
  const Chevron = open ? ChevronDown : ChevronRight

  return (
    <div>
      <button
        type="button"
        className={styles.toggle}
        aria-expanded={open}
        onClick={() => setOpen(!open)}
      >
        {supplies.length === 1
          ? '1 compra concluída'
          : `${supplies.length} compras concluídas`}
        <Chevron size={20} aria-hidden />
      </button>
      {open && (
        <ul className={styles.list}>
          {supplies.map(({ id, title, doneBy }) => (
            <li key={id} className={styles.done}>
              <span>{title}</span>
              {doneBy && (
                <span className={styles.line}>
                  Chegou, {whoOf(doneBy, user.id)},{' '}
                  {formatMoment(doneBy.at, patient.timeZone)}
                </span>
              )}
            </li>
          ))}
        </ul>
      )}
    </div>
  )
}
