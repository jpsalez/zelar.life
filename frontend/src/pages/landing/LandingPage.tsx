import { useEffect } from 'react'
import AskSection from './AskSection.tsx'
import DaySection from './DaySection.tsx'
import DownloadSection from './DownloadSection.tsx'
import EmergencySection from './EmergencySection.tsx'
import Hero from './Hero.tsx'
import styles from './Landing.module.css'
import HowSection from './HowSection.tsx'
import LandingFooter from './LandingFooter.tsx'
import LandingHeader from './LandingHeader.tsx'
import { useReveal } from './useReveal.ts'

export default function LandingPage() {
  useReveal()
  useEffect(() => {
    // Abre no topo, também ao recarregar e ao vir do login. Um link com âncora
    // vai até ela, que não existia quando o navegador a procurou.
    history.scrollRestoration = 'manual'
    const [navigation] = performance.getEntriesByType('navigation')
    const reloaded =
      (navigation as PerformanceNavigationTiming).type === 'reload'
    const target = !reloaded && document.getElementById(location.hash.slice(1))
    ;(target || document.documentElement).scrollIntoView({
      behavior: 'instant',
    })
    return () => {
      history.scrollRestoration = 'auto'
    }
  }, [])

  return (
    <div className={styles.page}>
      <LandingHeader />
      <main>
        <Hero />
        <HowSection />
        <DaySection />
        <AskSection />
        <EmergencySection />
        <DownloadSection />
      </main>
      <LandingFooter />
    </div>
  )
}
