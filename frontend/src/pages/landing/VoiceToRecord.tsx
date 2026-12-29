import { Check, Mic } from 'lucide-react'
import styles from './VoiceToRecord.module.css'

const BARS = [0.4, 0.8, 0.55, 1, 0.7, 0.9, 0.45, 0.75, 0.35]

// O que o Zelar faz, em uma cena: a fala vira registro.
export default function VoiceToRecord() {
  return (
    <div className={styles.scene}>
      <p className={styles.voice}>
        <span className={styles.mic}>
          <Mic size={18} aria-hidden />
        </span>
        Dei a losartana às oito
        <span className={styles.wave} aria-hidden>
          {BARS.map((height, index) => (
            <i
              key={height}
              style={{
                height: `${height}rem`,
                animationDelay: `${index * -0.17}s`,
              }}
            />
          ))}
        </span>
      </p>
      <p className={styles.record}>
        <span className={styles.check}>
          <Check size={20} strokeWidth={2.5} aria-hidden />
        </span>
        <span>
          <strong>Losartana 50 mg</strong>
          Dada às 08:00
        </span>
      </p>
    </div>
  )
}
