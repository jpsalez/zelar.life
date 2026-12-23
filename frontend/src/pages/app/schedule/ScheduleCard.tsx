import type { ReactNode } from 'react'
import Sheet from '../../../components/Sheet.tsx'
import { useIsDesktop } from '../../../hooks/useIsDesktop.ts'
import styles from './CardContent.module.css'
import FloatingCard from './FloatingCard.tsx'

type ScheduleCardProps = {
  open: boolean
  title: string
  anchor: HTMLElement | null
  onClose: () => void
  children: ReactNode
}

// Cartão curto de um bloco: flutuante no computador, folha de baixo no celular.
export default function ScheduleCard({
  open,
  children,
  ...card
}: ScheduleCardProps) {
  const isDesktop = useIsDesktop()

  if (isDesktop) {
    return (
      <FloatingCard open={open} {...card}>
        {children}
      </FloatingCard>
    )
  }
  return (
    <Sheet open={open} title={card.title} onClose={card.onClose}>
      <div className={styles.sheetBody}>{children}</div>
    </Sheet>
  )
}
