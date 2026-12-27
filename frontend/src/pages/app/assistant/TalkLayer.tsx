import { useRef, useState } from 'react'
import { Outlet, useLocation } from 'react-router'
import { useIsDesktop } from '../../../hooks/useIsDesktop.ts'
import { newId } from '../../../utils/id.ts'
import { talkScreen } from '../navigation.ts'
import { type AppContext, useAppContext } from '../useAppContext.ts'
import TalkPanel, { type Talk } from './TalkPanel.tsx'

// Falar em cada tela: acrescenta o `openTalk` ao contexto e mostra o painel por
// cima da tela aberta, sem sair dela.
export default function TalkLayer() {
  const context = useAppContext()
  const { pathname } = useLocation()
  const isDesktop = useIsDesktop()
  const [talk, setTalk] = useState<Talk | null>(null)
  const opener = useRef<HTMLElement | null>(null)
  // O painel é da tela em que foi aberto.
  if (talk && talk.pathname !== pathname) setTalk(null)

  function openTalk(message?: string) {
    const screen = talkScreen(pathname)
    if (!screen || talk) return
    opener.current = document.activeElement as HTMLElement | null
    setTalk({ id: newId(), pathname, screen, message, isDesktop })
  }

  function closeTalk() {
    setTalk(null)
    requestAnimationFrame(() => opener.current?.focus())
  }

  return (
    <>
      <Outlet context={{ ...context, openTalk } satisfies AppContext} />
      <TalkPanel talk={talk} onClose={closeTalk} />
    </>
  )
}
