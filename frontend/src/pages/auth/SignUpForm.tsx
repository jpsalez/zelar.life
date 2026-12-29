import { Mail, Smartphone, UserRound } from 'lucide-react'
import { useState } from 'react'
import { useNavigate } from 'react-router'
import { useHomePath } from '../../hooks/useHomePath.ts'
import { signUp } from '../../api/auth.ts'
import LegalLink from '../../components/legal/LegalLink.tsx'
import FormError from '../../components/FormError.tsx'
import PasswordField from '../../components/PasswordField.tsx'
import TextField from '../../components/TextField.tsx'
import { useFormSubmit } from '../../hooks/useFormSubmit.ts'
import { formatPhone } from '../../utils/formatPhone.ts'
import styles from './auth.module.css'

type SignUpFormProps = { inviteCode?: string }

export default function SignUpForm({ inviteCode }: SignUpFormProps) {
  const navigate = useNavigate()
  const home = useHomePath()
  const [phone, setPhone] = useState('')

  const { handleSubmit, error, pending } = useFormSubmit(async (form) => {
    await signUp({
      name: String(form.get('name')),
      email: String(form.get('email')),
      phone,
      password: String(form.get('password')),
      inviteCode,
    })
    navigate(home)
  })

  const submitLabel = inviteCode ? 'Criar conta e aceitar' : 'Criar conta'

  return (
    <form className={styles.form} onSubmit={handleSubmit}>
      <TextField
        label="Nome"
        icon={UserRound}
        name="name"
        autoComplete="name"
        required
      />
      <TextField
        label="E-mail"
        icon={Mail}
        name="email"
        type="email"
        autoComplete="email"
        placeholder="voce@email.com"
        required
      />
      <TextField
        label="Celular"
        icon={Smartphone}
        name="phone"
        type="tel"
        inputMode="numeric"
        autoComplete="tel-national"
        placeholder="(11) 91234-5678"
        pattern="\(\d{2}\) \d{4,5}-\d{4}"
        title="Celular com DDD, por exemplo (11) 91234-5678"
        hint="Usado nos botões de ligar, inclusive na emergência."
        value={phone}
        onChange={(event) => setPhone(formatPhone(event.target.value))}
        required
      />
      <PasswordField
        name="password"
        autoComplete="new-password"
        minLength={8}
        hint="Pelo menos 8 caracteres."
        required
      />
      {/* Os textos ficam fora do <label>: tocar neles não é aceitar. */}
      <div className={styles.checkbox}>
        <input
          type="checkbox"
          id="terms"
          name="terms"
          aria-label="Li e aceito os Termos de Uso e a Política de Privacidade"
          required
        />
        <div>
          <label htmlFor="terms">Li e aceito</label> os{' '}
          <LegalLink document="terms" /> e a <LegalLink document="privacy" />
        </div>
      </div>
      <FormError message={error} />
      <button className="button" disabled={pending}>
        {pending ? 'Criando conta…' : submitLabel}
      </button>
    </form>
  )
}
