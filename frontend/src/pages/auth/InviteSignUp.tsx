import { MailX } from 'lucide-react'
import { useEffect, useState } from 'react'
import { Link, useParams } from 'react-router'
import { getInvite, type Invite } from '../../api/auth.ts'
import SignUpForm from './SignUpForm.tsx'
import styles from './auth.module.css'

export default function InviteSignUp() {
  const { code = '' } = useParams()
  // undefined enquanto carrega; null quando o convite não existe.
  const [invite, setInvite] = useState<Invite | null>()

  useEffect(() => {
    getInvite(code).then(setInvite)
  }, [code])

  if (invite === undefined) {
    return <p className={styles.muted}>Carregando convite…</p>
  }

  if (!invite?.valid) {
    const askFor = invite
      ? `Peça um novo para ${invite.inviterName}.`
      : 'Peça um novo à família.'
    return (
      <>
        <span className={styles.statusIcon}>
          <MailX aria-hidden size={28} />
        </span>
        <div className={styles.heading}>
          <h1>Este convite não vale mais</h1>
          <p className={styles.muted}>{askFor}</p>
        </div>
        <Link to="/entrar" className="button">
          Entrar
        </Link>
      </>
    )
  }

  return (
    <>
      <div className={styles.invite}>
        <span className={styles.avatar} aria-hidden>
          {invite.inviterName[0]}
        </span>
        <p>
          <strong>{invite.inviterName}</strong> convidou você para o Zelar
          <br />
          <span className={styles.role}>{invite.role}</span>
        </p>
      </div>
      <div className={styles.heading}>
        <h1>Cuide de {invite.patientName} com a família</h1>
        <p className={styles.muted}>Crie sua conta para aceitar o convite.</p>
      </div>
      <SignUpForm inviteCode={code} inviteEmail={invite.email} />
      <p className={styles.footer}>
        Já tem conta?{' '}
        <Link to={`/entrar?convite=${code}`} className="link">
          Entrar e aceitar
        </Link>
      </p>
    </>
  )
}
