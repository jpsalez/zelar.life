import { useEffect } from 'react'

// `data-shown` acompanha cada `data-reveal` que está na tela, e `data-above` diz
// que ele saiu por cima, para voltar de lá. O movimento fica no CSS.
export function useReveal() {
  useEffect(() => {
    const observer = new IntersectionObserver(
      (entries) => {
        for (const { isIntersecting, target, boundingClientRect } of entries) {
          target.toggleAttribute('data-shown', isIntersecting)
          if (!isIntersecting)
            target.toggleAttribute('data-above', boundingClientRect.top < 0)
        }
      },
      { rootMargin: '-6% 0px -12%' },
    )
    document
      .querySelectorAll('[data-reveal]')
      .forEach((element) => observer.observe(element))
    return () => observer.disconnect()
  }, [])
}
