import { X } from 'lucide-react'
import { useEffect, useEffectEvent, useRef } from 'react'
import Sheet from '../../../components/Sheet.tsx'
import { useIsDesktop } from '../../../hooks/useIsDesktop.ts'
import type { TalkScreen } from '../navigation.ts'
import styles from './Talk.module.css'
import TalkConversation from './TalkConversation.tsx'

export type Talk = {
  id: string
  pathname: string
  screen: TalkScreen
  message?: string // escrita no campo da tela; sem ela, começa a gravar
  isDesktop: boolean // a moldura em que abriu
}

type TalkPanelProps = { talk: Talk | null; onClose: () => void }

const TITLE = 'Falar'

// Celular: uma folha. Computador: um painel no canto, sem escurecer a tela.
export default function TalkPanel({ talk, onClose }: TalkPanelProps) {
  const wide = useIsDesktop()
  // Trocar de moldura com o painel aberto remontaria a conversa: a mensagem
  // iria de novo e o microfone religaria.
  const isDesktop = talk?.isDesktop ?? wide
  const panel = useRef<HTMLElement>(null)
  const floating = isDesktop && talk !== null

  const closeOnEscape = useEffectEvent((event: KeyboardEvent) => {
    // Com um diálogo ou menu aberto por cima, o Esc é dele.
    if (event.key !== 'Escape' || event.defaultPrevented) return
    if (document.querySelector('dialog:modal, :popover-open')) return
    onClose()
  })
  useEffect(() => {
    if (!floating) return
    panel.current?.focus()
    const listen = (event: KeyboardEvent) => closeOnEscape(event)
    document.addEventListener('keydown', listen)
    return () => document.removeEventListener('keydown', listen)
  }, [floating])

  const conversation = talk && (
    <TalkConversation key={talk.id} talk={talk} onClose={onClose} />
  )

  if (!isDesktop) {
    return (
      <Sheet open={talk !== null} title={TITLE} onClose={onClose}>
        {conversation}
      </Sheet>
    )
  }
  if (!talk) return null

  return (
    <section
      ref={panel}
      tabIndex={-1}
      role="dialog"
      aria-label={TITLE}
      className={styles.panel}
    >
      <header className={styles.head}>
        <h2>{TITLE}</h2>
        <button
          type="button"
          className={styles.close}
          aria-label="Fechar"
          onClick={onClose}
        >
          <X size={22} aria-hidden />
        </button>
      </header>
      <div className={styles.scroller}>{conversation}</div>
    </section>
  )
}
