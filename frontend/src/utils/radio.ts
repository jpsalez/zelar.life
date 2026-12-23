import type { KeyboardEvent } from 'react'

export type Option<T extends string> = { value: T; label: string }

const STEPS: Record<string, number> = {
  ArrowRight: 1,
  ArrowDown: 1,
  ArrowLeft: -1,
  ArrowUp: -1,
}

// Setas movem a seleção de um grupo de rádio e levam o foco junto.
export function radioKeyHandler<T extends string>(
  values: T[],
  value: T | null,
  onChange: (value: T) => void,
) {
  return (event: KeyboardEvent<HTMLElement>) => {
    const step = STEPS[event.key]
    if (!step) return
    event.preventDefault()
    const current = values.findIndex((candidate) => candidate === value)
    // Sem seleção, a seta para a direita vai ao primeiro e a da esquerda ao último.
    const from = current >= 0 ? current : step > 0 ? -1 : 0
    const next = (from + step + values.length) % values.length
    onChange(values[next])
    event.currentTarget
      .querySelectorAll<HTMLElement>('[role="radio"]')
      [next].focus()
  }
}

// De um mapa de rótulos para as opções de um grupo de escolha.
export function toOptions<T extends string>(labels: Record<T, string>) {
  return (Object.keys(labels) as T[]).map((value) => ({
    value,
    label: labels[value],
  }))
}
