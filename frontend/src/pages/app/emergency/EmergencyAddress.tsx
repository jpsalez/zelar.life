import { useEffect, useState } from 'react'
import styles from './EmergencyScreen.module.css'

const COPIED_MS = 3000

// `address` indefinido: a ficha não chegou; vazio: não foi cadastrado.
export default function EmergencyAddress({ address }: { address?: string }) {
  const [copied, setCopied] = useState(false)

  useEffect(() => {
    if (!copied) return
    const timer = setTimeout(() => setCopied(false), COPIED_MS)
    return () => clearTimeout(timer)
  }, [copied])

  return (
    <div className={`card ${styles.address}`}>
      <div>
        <h3 className="label">Endereço para o 192</h3>
        {address && <strong>{address}</strong>}
        {address === '' && (
          <p>Endereço não cadastrado. Peça a quem organiza o cuidado.</p>
        )}
      </div>
      {/* Fora de contexto seguro (IP na rede local) não há `clipboard`. */}
      {address && navigator.clipboard && (
        <button
          type="button"
          className={styles.textButton}
          onClick={() =>
            navigator.clipboard.writeText(address).then(() => setCopied(true))
          }
        >
          <span role="status">{copied ? 'Copiado' : 'Copiar'}</span>
        </button>
      )}
    </div>
  )
}
