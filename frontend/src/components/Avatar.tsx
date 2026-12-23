import styles from './Avatar.module.css'

// O círculo com as iniciais; a cor muda pela `className` de quem usa.
export default function Avatar({
  label,
  className = '',
}: {
  label: string
  className?: string
}) {
  return (
    <span className={`${styles.avatar} ${className}`} aria-hidden>
      {label}
    </span>
  )
}
