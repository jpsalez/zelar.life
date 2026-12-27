import { useEffect } from 'react'
import { useLocation, useNavigate } from 'react-router'

// Tocar numa notificação abre a tela do aviso, no paciente dele. Com o app
// aberto, o service worker pede por mensagem; fechado, o endereço já vem assim.
export function useNotificationTarget(selectPatient: (id: string) => void) {
  const navigate = useNavigate()
  const { pathname, search } = useLocation()

  useEffect(() => {
    const open = ({ data }: MessageEvent) => {
      if (data?.open) void navigate(data.open)
    }
    navigator.serviceWorker?.addEventListener('message', open)
    return () => navigator.serviceWorker?.removeEventListener('message', open)
  }, [navigate])

  const asked = new URLSearchParams(search).get('paciente')
  useEffect(() => {
    if (!asked) return
    selectPatient(asked)
    void navigate(pathname, { replace: true })
  }, [asked, pathname, navigate, selectPatient])
}
