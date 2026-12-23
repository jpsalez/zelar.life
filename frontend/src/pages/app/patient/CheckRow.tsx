import styles from './Patient.module.css'

type CheckRowProps = {
  title: string
  text?: string
  checked: boolean
  disabled?: boolean
  onChange?: (checked: boolean) => void
}

export default function CheckRow({
  title,
  text,
  checked,
  disabled,
  onChange,
}: CheckRowProps) {
  return (
    <label className={styles.check}>
      <input
        type="checkbox"
        checked={checked}
        disabled={disabled}
        onChange={(event) => onChange?.(event.target.checked)}
      />
      <span className={styles.personText}>
        <strong>{title}</strong>
        {text && <span>{text}</span>}
      </span>
    </label>
  )
}
