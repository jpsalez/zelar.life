import { lazy, Suspense } from 'react'
import { Navigate, useLocation } from 'react-router'
import { isInstalled } from '../../offline/push.ts'
import { getCurrentUser } from '../../api/session.ts'
// Já na abertura: a oferta de instalar chega antes de a página carregar.
import '../../hooks/useInstallPrompt.ts'

const LandingPage = lazy(() => import('./LandingPage.tsx'))

// A raiz: quem já entrou ou abriu o app instalado segue para dentro; os outros
// veem a apresentação, que em /apresentacao aparece para todos.
export default function Home() {
  const isRoot = useLocation().pathname === '/'
  if (isRoot && (getCurrentUser() || isInstalled()))
    return <Navigate to="/assistente" replace />
  return (
    <Suspense>
      <LandingPage />
    </Suspense>
  )
}
