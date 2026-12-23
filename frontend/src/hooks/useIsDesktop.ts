import { useSyncExternalStore } from 'react'

// 1000px repete o ponto de quebra do computador no CSS.
const DESKTOP = '(min-width: 1000px)'

function subscribe(notify: () => void) {
  const query = matchMedia(DESKTOP)
  query.addEventListener('change', notify)
  return () => query.removeEventListener('change', notify)
}

export const useIsDesktop = () =>
  useSyncExternalStore(subscribe, () => matchMedia(DESKTOP).matches)
