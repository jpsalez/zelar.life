import { KeyRound } from 'lucide-react'
import type { ComponentProps } from 'react'
import TextField from './TextField.tsx'

type CodeFieldProps = Omit<
  ComponentProps<typeof TextField>,
  'label' | 'icon' | 'name'
>

// O código da verificação em duas etapas: os 6 dígitos do aplicativo ou um
// código de recuperação, que tem letras.
export default function CodeField(props: CodeFieldProps) {
  return (
    <TextField
      label="Código"
      icon={KeyRound}
      name="code"
      autoComplete="one-time-code"
      autoCapitalize="characters"
      spellCheck={false}
      maxLength={40}
      required
      {...props}
    />
  )
}
