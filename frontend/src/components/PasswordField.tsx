import { Eye, EyeOff, LockKeyhole } from 'lucide-react'
import { useState, type ComponentProps } from 'react'
import TextField from './TextField.tsx'
import styles from './PasswordField.module.css'

type PasswordFieldProps = Omit<
  ComponentProps<typeof TextField>,
  'type' | 'label' | 'icon' | 'action'
>

export default function PasswordField(props: PasswordFieldProps) {
  const [visible, setVisible] = useState(false)
  const Icon = visible ? EyeOff : Eye

  return (
    <TextField
      {...props}
      label="Senha"
      icon={LockKeyhole}
      type={visible ? 'text' : 'password'}
      action={
        <button
          type="button"
          className={styles.toggle}
          aria-label="Mostrar senha"
          aria-pressed={visible}
          onClick={() => setVisible(!visible)}
        >
          <Icon aria-hidden size={22} />
        </button>
      }
    />
  )
}
