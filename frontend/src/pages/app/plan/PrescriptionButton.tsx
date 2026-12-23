import { Camera } from 'lucide-react'
import { useRef } from 'react'

type PrescriptionButtonProps = {
  className: string
  label?: string
  onFile: (photo: File) => void
}

// Abre a câmera (ou o seletor de fotos) e entrega a foto da receita.
export default function PrescriptionButton({
  className,
  label = 'Foto da receita',
  onFile,
}: PrescriptionButtonProps) {
  const input = useRef<HTMLInputElement>(null)

  return (
    <>
      <button
        type="button"
        className={className}
        onClick={() => input.current?.click()}
      >
        <Camera size={20} aria-hidden />
        {label}
      </button>
      <input
        ref={input}
        type="file"
        accept="image/*"
        capture="environment"
        hidden
        onChange={(event) => {
          const photo = event.target.files?.[0]
          event.target.value = ''
          if (photo) onFile(photo)
        }}
      />
    </>
  )
}
