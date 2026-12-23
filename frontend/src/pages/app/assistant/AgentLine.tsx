import { Check } from 'lucide-react'
import { Link } from 'react-router'
import type { AgentAction } from '../../../api/assistant.ts'
import styles from './Assistant.module.css'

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
            <Link to={source.to} className="link">
              {source.label}
            </Link>
          </li>
        )}
      </ul>
    </details>
  )
}
