import { Phone } from 'lucide-react'
import Sheet from '../../../components/Sheet.tsx'
import FormError from '../../../components/FormError.tsx'
import styles from './EmergencyConfirm.module.css'

type EmergencyConfirmProps = {
  open: boolean
  pending: boolean
  failed: boolean
  onConfirm: () => void
  onCancel: () => void
}

export default function EmergencyConfirm({
  open,
  pending,
  failed,
  onConfirm,
  onCancel,
}: EmergencyConfirmProps) {
  return (
    <Sheet
      open={open}
      size="dialog"
      title="Chamar emergência?"
      onClose={onCancel}
    >
      <div className={styles.body}>
        <p>
          Os familiares, quem está em turno e quem organiza o cuidado serão
          avisados com som alto.
        </p>
        {failed && (
          <>
            <FormError message="Não deu para avisar a família. Ligue 192 agora." />
            <a href="tel:192" className={`button ${styles.confirm}`}>
              <Phone size={20} aria-hidden />
              Ligar 192
            </a>
          </>
        )}
        {/* "Voltar" vem primeiro no DOM: recebe o foco e, na tela, fica embaixo,
            onde o polegar acabou de tocar. */}
        <div className={styles.actions}>
          <button
            type="button"
            className="button button-secondary"
            onClick={onCancel}
          >
            Voltar
          </button>
          <button
            type="button"
            // Na falha, a principal é ligar.
            className={
              failed ? 'button button-secondary' : `button ${styles.confirm}`
            }
            disabled={pending}
            onClick={onConfirm}
          >
            {failed ? 'Tentar de novo' : 'Sim, é emergência'}
          </button>
        </div>
      </div>
    </Sheet>
  )
}
