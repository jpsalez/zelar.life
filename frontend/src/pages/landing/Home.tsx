import { lazy, Suspense } from 'react'
import { Navigate } from 'react-router'
import { isInstalled } from '../../offline/push.ts'
// Já na abertura: a oferta de instalar chega antes de a página carregar.
import '../../hooks/useInstallPrompt.ts'

const LandingPage = lazy(() => import('./LandingPage.tsx'))

// A raiz é a apresentação, para todos; só o app instalado segue para dentro.
export default function Home() {
  if (isInstalled()) return <Navigate to="/assistente" replace />
  return (
    <Suspense>
      <LandingPage />
    </Suspense>
  )
}
