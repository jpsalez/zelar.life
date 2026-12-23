import { type MouseEvent, type PointerEvent, useRef } from 'react'

const SLOP_PX = 8
const PROJECTION_MS = 200
const EASE_SLOPE = 2.25 // inclinação inicial da curva `--ease-drawer`

type Drag = {
  pointerId: number
  startX: number
  startY: number
  origin: number
  x: number
  time: number
  velocity: number // px/ms
  moved: boolean
}

// Arrasta a tela deslocada de volta: segue o dedo 1:1 e, ao soltar, decide pela
// posição projetada com a velocidade. Pode pegar a tela no meio da animação.
export function useMenuDrag(open: boolean, onSettle: (open: boolean) => void) {
  const screen = useRef<HTMLDivElement>(null)
  const body = useRef<HTMLDivElement>(null)
  const drag = useRef<Drag | null>(null)
  const dragged = useRef(false)

  // A tela, o arco e os itens do menu: cada um calcula no CSS a sua posição a
  // partir de `--menu-progress`.
  const moving = () => [
    screen.current!,
    ...body.current!.parentElement!.querySelectorAll<HTMLElement>(
      '[data-menu-motion]',
    ),
  ]

  function place(x: number) {
    const progress = `${x / body.current!.offsetWidth}`
    for (const element of moving()) {
      element.style.setProperty('--menu-progress', progress)
    }
  }

  // Devolve a posição ao CSS, que anima dali até aberto ou fechado. Só quem foi
  // arrastado e solto (`thrown`) troca a transição: um toque usa a do CSS.
  function release(thrown?: { duration: string }) {
    for (const element of moving()) {
      delete element.dataset.dragging
      element.style.removeProperty('--menu-progress')
      if (!thrown) continue
      element.style.transitionDelay = '0s'
      element.style.transitionDuration = thrown.duration
      // Já vem em movimento: a curva de abrir pelo botão começaria parada.
      element.style.transitionTimingFunction = 'var(--ease-drawer)'
    }
    drag.current = null
  }

  // Terminado o movimento, a próxima abertura volta à sequência normal.
  function settled() {
    for (const element of moving()) {
      element.style.transitionDelay = ''
      element.style.transitionDuration = ''
      element.style.transitionTimingFunction = ''
    }
  }

  function onPointerDown(event: PointerEvent) {
    dragged.current = false
    if (!event.isPrimary || !screen.current || !body.current) return
    const x = new DOMMatrix(getComputedStyle(screen.current).transform).m41
    if (x <= 0) return
    for (const element of moving()) element.dataset.dragging = ''
    place(x)
    drag.current = {
      pointerId: event.pointerId,
      startX: event.clientX,
      startY: event.clientY,
      origin: x,
      x,
      time: event.timeStamp,
      velocity: 0,
      moved: false,
    }
  }

  function onPointerMove(event: PointerEvent) {
    const current = drag.current
    if (current?.pointerId !== event.pointerId) return
    const distance = event.clientX - current.startX
    if (!current.moved) {
      const across = Math.abs(distance)
      const down = Math.abs(event.clientY - current.startY)
      if (Math.max(across, down) < SLOP_PX) return
      if (down > across) return release() // é rolagem
      current.moved = true
      event.currentTarget.setPointerCapture(event.pointerId)
    }
    const width = body.current!.offsetWidth
    const raw = Math.max(current.origin + distance, 0)
    const x = raw > width ? width + (raw - width) * 0.2 : raw
    current.velocity = (x - current.x) / (event.timeStamp - current.time || 1)
    current.x = x
    current.time = event.timeStamp
    place(x)
  }

  function onPointerEnd(event: PointerEvent) {
    const current = drag.current
    if (current?.pointerId !== event.pointerId) return
    if (!current.moved) return release()
    dragged.current = true
    // Parou antes de soltar: não há inércia.
    const velocity = event.timeStamp - current.time > 80 ? 0 : current.velocity
    const width = body.current!.offsetWidth
    const stayOpen = current.x + velocity * PROJECTION_MS > width / 2
    const remaining = (stayOpen ? width : 0) - current.x
    const flung = velocity * remaining > 0
    const duration = (EASE_SLOPE * remaining) / velocity
    release({
      duration: flung ? `${Math.min(Math.max(duration, 180), 350)}ms` : '',
    })
    if (stayOpen !== open) onSettle(stayOpen)
  }

  // O clique que encerra um arraste não é um toque.
  // `detail` 0 é clique de teclado ou leitor de tela, que sempre passa.
  function onClickCapture(event: MouseEvent) {
    if (!dragged.current || event.detail === 0) return
    dragged.current = false
    event.preventDefault()
    event.stopPropagation()
  }

  return {
    screen,
    body,
    settled,
    handlers: {
      onPointerDown,
      onPointerMove,
      onPointerUp: onPointerEnd,
      onPointerCancel: onPointerEnd,
      onClickCapture,
    },
  }
}
