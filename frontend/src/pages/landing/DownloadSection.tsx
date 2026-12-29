import { Download, Smartphone } from 'lucide-react'
import { useState } from 'react'
import { Link } from 'react-router'
import tasks from '../../assets/screen-tasks.webp'
import Sheet from '../../components/Sheet.tsx'
import { useInstallPrompt } from '../../hooks/useInstallPrompt.ts'
import { useIsDesktop } from '../../hooks/useIsDesktop.ts'
import { isIOS } from '../../offline/push.ts'
import QrCode from '../app/security/QrCode.tsx'
import styles from './DownloadSection.module.css'
import landing from './Landing.module.css'

const IOS_STEPS = [
  'Abra zelar.life no Safari.',
  'Toque em Compartilhar.',
  'Escolha "Adicionar à Tela de Início".',
]
const ANDROID_STEPS = [
  'Abra zelar.life no Chrome do celular.',
  'Toque nos três pontos, no alto da tela.',
  'Escolha "Instalar app" ou "Adicionar à tela inicial".',
]

export default function DownloadSection() {
  const install = useInstallPrompt()
  const isDesktop = useIsDesktop()
  const [stepsOpen, setStepsOpen] = useState(false)
  const ios = isIOS()
  const steps = ios ? IOS_STEPS : ANDROID_STEPS

  return (
    <>
      <section id="baixar" className={`${landing.section} ${landing.dark}`}>
        <div className={`${landing.wrap} ${landing.split}`}>
          <div className={landing.text} data-reveal>
            <h2 className={landing.title}>Leve o Zelar no celular</h2>
            <p className={landing.lead}>
              Um ícone na tela inicial, e o Zelar abre em tela cheia.
            </p>
            <div className={landing.actions}>
              {!ios && (
                <a
                  href="/zelar.apk"
                  download
                  className={`button ${styles.primary}`}
                >
                  <Download size={20} aria-hidden />
                  Baixar para Android
                </a>
              )}
              {/* No computador a oferta do navegador instalaria ali. */}
              <button
                type="button"
                className={`button ${ios ? styles.primary : styles.secondary}`}
                onClick={
                  install && !isDesktop ? install : () => setStepsOpen(true)
                }
              >
                <Smartphone size={20} aria-hidden />
                Instalar pelo navegador
              </button>
            </div>
            {isDesktop && (
              <figure className={styles.code}>
                <QrCode
                  text="https://zelar.life/apresentacao#baixar"
                  label="Código para abrir esta página no celular"
                />
                <figcaption>
                  Está no computador? Aponte a câmera do celular para abrir esta
                  página nele.
                </figcaption>
              </figure>
            )}
            <p className={styles.account}>
              Prefere usar no computador?{' '}
              <Link to="/cadastro" className={landing.underlined}>
                Criar conta
              </Link>
            </p>
          </div>
          <img
            src={tasks}
            width={780}
            height={1688}
            loading="lazy"
            className={styles.phone}
            alt="Tela de Tarefas do Zelar no celular, com os remédios e as rotinas da manhã"
            data-reveal
          />
        </div>
      </section>
      <Sheet
        open={stepsOpen}
        size="dialog"
        title="Instalar pelo navegador"
        onClose={() => setStepsOpen(false)}
      >
        <ol className={styles.steps}>
          {steps.map((step) => (
            <li key={step}>{step}</li>
          ))}
        </ol>
      </Sheet>
    </>
  )
}
