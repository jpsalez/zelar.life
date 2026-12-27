import { Mic } from 'lucide-react'
import { useLocation } from 'react-router'
import { talkScreen } from '../navigation.ts'
import { useAppContext } from '../useAppContext.ts'
import styles from './TalkButton.module.css'

// "head": no computador, na linha do título. "bar": no celular, na barra de
// baixo, só o ícone quando divide a barra com outro botão.
export default function TalkButton({ place }: { place: 'head' | 'bar' }) {
  const { patient, openTalk } = useAppContext()
  const { pathname } = useLocation()
  if (patient.assistantOff || !talkScreen(pathname)) return null

  return (
    <button
      type="button"
      className={`button button-secondary ${styles[place]}`}
      aria-label="Falar"
      onClick={() => openTalk()}
    >
      <Mic size={20} aria-hidden />
      <span>Falar</span>
    </button>
  )
}
