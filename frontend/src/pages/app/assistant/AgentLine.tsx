import { Check } from 'lucide-react'
import { Link } from 'react-router'
import type { AgentAction } from '../../../api/assistant.ts'
import { SCREENS } from '../navigation.ts'
import styles from './Assistant.module.css'

// O servidor pode citar telas que o app ainda não tem.
const isScreen = (to: string) =>
  Object.values(SCREENS).some((screen) => screen.to === to)

// Sempre visível; os detalhes do que o agente fez abrem em linha.
export default function AgentLine({ action }: { action: AgentAction }) {
  const { agent, summary, details, source } = action

  return (
    <details className={styles.agent}>
      <summary>
        <Check size={14} aria-hidden />
        {agent}
      </summary>
      <ul>
        <li>{summary}</li>
        {details.map((detail) => (
          <li key={detail}>{detail}</li>
        ))}
        {source && (
          <li>
            Fonte:{' '}
            {isScreen(source.to) ? (
              <Link to={source.to} className="link">
                {source.label}
              </Link>
            ) : (
              source.label
            )}
          </li>
        )}
      </ul>
    </details>
  )
}
