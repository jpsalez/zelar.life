import { Link } from 'react-router'
import SignUpForm from './SignUpForm.tsx'
import styles from './auth.module.css'

export default function SignUp() {
  return (
    <>
      <div className={styles.heading}>
        <h1>Criar conta</h1>
        <p className={styles.muted}>
          Depois você cadastra o paciente e convida quem ajuda no cuidado.
        </p>
      </div>
      <SignUpForm />
      <p className={styles.footer}>
        Já tem conta?{' '}
        <Link to="/entrar" className="link">
          Entrar
        </Link>
      </p>
    </>
  )
}
