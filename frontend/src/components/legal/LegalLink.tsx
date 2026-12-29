import { useState } from 'react'
import Sheet from '../Sheet.tsx'
import styles from './LegalLink.module.css'
import { LEGAL_TEXTS, type LegalDocument } from './legalTexts.ts'

// O nome do documento, no meio de uma frase, que abre o texto por cima da tela.
export default function LegalLink({ document }: { document: LegalDocument }) {
  const [open, setOpen] = useState(false)
  const { title, sections } = LEGAL_TEXTS[document]

  return (
    <>
      <button
        type="button"
        className={styles.link}
        onClick={() => setOpen(true)}
      >
        {title}
      </button>
      <Sheet
        open={open}
        size="form"
        title={title}
        onClose={() => setOpen(false)}
      >
        <div className={styles.text}>
          {sections.map(({ heading, text }) => (
            <section key={heading}>
              <h3>{heading}</h3>
              <p>{text}</p>
            </section>
          ))}
        </div>
      </Sheet>
    </>
  )
}
